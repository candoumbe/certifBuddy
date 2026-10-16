using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace CertifBuddy.Application.UserCollections;

public sealed class XlsxTableReader
{
    private static readonly XNamespace SpreadsheetNamespace =
        "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace OfficeRelationshipNamespace =
        "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationshipNamespace =
        "http://schemas.openxmlformats.org/package/2006/relationships";

    public TabularTable Read(
        Stream stream,
        TabularImportOptions options,
        CancellationToken cancellationToken = default)
    {
        if (options.HeaderRowNumber is < 1 or > TabularFileLimits.MaximumHeaderRowNumber)
        {
            return EmptyTable(options, [
                new TabularImportError(
                    "$.headerRowNumber",
                    "invalid_header_row",
                    $"headerRowNumber must be between 1 and {TabularFileLimits.MaximumHeaderRowNumber}.")
            ]);
        }

        byte[] bytes;
        try
        {
            bytes = TabularFileLimits.ReadBounded(stream);
        }
        catch (TabularFileException exception)
        {
            return EmptyTable(options, [
                new TabularImportError("$file", exception.Code, exception.Message)
            ]);
        }

        try
        {
            using var input = new MemoryStream(bytes, writable: false);
            using var archive = new ZipArchive(input, ZipArchiveMode.Read);
            ValidateArchive(archive);

            var workbook = LoadRequiredXml(archive, "xl/workbook.xml");
            var relationships = LoadRequiredXml(archive, "xl/_rels/workbook.xml.rels");
            var sheets = ReadSheets(workbook, relationships);
            var sheetNames = sheets.Select(sheet => sheet.Name).ToArray();
            if (sheetNames.Length == 0 || sheetNames.Distinct(StringComparer.Ordinal).Count() != sheetNames.Length)
            {
                throw new TabularFileException("invalid_xlsx", "The workbook must contain uniquely named worksheets.");
            }

            if (options.SheetName is null && sheets.Count > 1)
            {
                return new TabularTable("xlsx", sheetNames, null, options.HeaderRowNumber, [], [], []);
            }

            var selectedSheet = options.SheetName is null ? sheets[0] : sheets.FirstOrDefault(
                sheet => string.Equals(sheet.Name, options.SheetName, StringComparison.Ordinal));
            if (selectedSheet is null)
            {
                return EmptyTable(options, [
                    new TabularImportError("$.sheetName", "unknown_sheet", "The selected worksheet does not exist.")
                ], sheetNames);
            }

            var sheetDocument = LoadRequiredXml(archive, selectedSheet.Path);
            var sharedStrings = ReadSharedStrings(archive);
            return ReadWorksheet(
                sheetDocument,
                sharedStrings,
                sheetNames,
                selectedSheet.Name,
                options.HeaderRowNumber,
                cancellationToken);
        }
        catch (TabularFileException exception)
        {
            return EmptyTable(options, [
                new TabularImportError("$file", exception.Code, exception.Message)
            ]);
        }
        catch (InvalidDataException)
        {
            return EmptyTable(options, [
                new TabularImportError("$file", "invalid_xlsx", "The file is not a valid XLSX workbook.")
            ]);
        }
        catch (XmlException)
        {
            return EmptyTable(options, [
                new TabularImportError("$file", "invalid_xlsx", "The workbook contains invalid or unsafe XML.")
            ]);
        }
        catch (IOException)
        {
            return EmptyTable(options, [
                new TabularImportError("$file", "invalid_xlsx", "The workbook could not be read.")
            ]);
        }
        catch (OverflowException)
        {
            return EmptyTable(options, [
                new TabularImportError("$file", "invalid_xlsx", "The workbook contains an invalid numeric reference.")
            ]);
        }
        catch (ArgumentException)
        {
            return EmptyTable(options, [
                new TabularImportError("$file", "invalid_xlsx", "The workbook contains invalid archive metadata.")
            ]);
        }
    }

    private static void ValidateArchive(ZipArchive archive)
    {
        if (archive.Entries.Count > TabularFileLimits.MaximumXlsxEntries)
        {
            throw new TabularFileException(
                "too_many_archive_entries",
                $"XLSX archives may contain at most {TabularFileLimits.MaximumXlsxEntries} entries.");
        }

        long expandedBytes = 0;
        foreach (var entry in archive.Entries)
        {
            expandedBytes = checked(expandedBytes + entry.Length);
            if (expandedBytes > TabularFileLimits.MaximumExpandedXlsxBytes)
            {
                throw new TabularFileException(
                    "xlsx_expanded_too_large",
                    $"The expanded XLSX archive must not exceed {TabularFileLimits.MaximumExpandedXlsxBytes} bytes.");
            }

            if (string.Equals(entry.FullName, "xl/vbaProject.bin", StringComparison.OrdinalIgnoreCase))
            {
                throw new TabularFileException("macros_not_supported", "Macro-enabled workbooks are not supported.");
            }
        }
    }

    private static IReadOnlyList<Worksheet> ReadSheets(XDocument workbook, XDocument relationships)
    {
        var targets = relationships
            .Root?
            .Elements(PackageRelationshipNamespace + "Relationship")
            .ToDictionary(
                element => (string?)element.Attribute("Id") ?? string.Empty,
                element => (
                    Target: (string?)element.Attribute("Target") ?? string.Empty,
                    IsExternal: string.Equals(
                        (string?)element.Attribute("TargetMode"),
                        "External",
                        StringComparison.OrdinalIgnoreCase)),
                StringComparer.Ordinal)
            ?? throw new TabularFileException("invalid_xlsx", "The workbook relationships are missing.");

        var sheets = new List<Worksheet>();
        foreach (var sheet in workbook.Root?.Element(SpreadsheetNamespace + "sheets")?
                     .Elements(SpreadsheetNamespace + "sheet")
                 ?? [])
        {
            var name = (string?)sheet.Attribute("name");
            var relationshipId = (string?)sheet.Attribute(OfficeRelationshipNamespace + "id");
            if (string.IsNullOrWhiteSpace(name)
                || string.IsNullOrWhiteSpace(relationshipId)
                || !targets.TryGetValue(relationshipId, out var relationship)
                || relationship.IsExternal)
            {
                throw new TabularFileException("invalid_xlsx", "A worksheet relationship is invalid.");
            }

            sheets.Add(new Worksheet(name, ResolveWorksheetPath(relationship.Target)));
        }

        return sheets;
    }

    private static string ResolveWorksheetPath(string target)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            throw new TabularFileException("invalid_xlsx", "A worksheet path is missing.");
        }

        var normalized = target.StartsWith("/", StringComparison.Ordinal)
            ? target[1..]
            : $"xl/{target}";
        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Any(segment => segment is "." or "..")
            || !string.Equals(string.Join('/', segments), normalized, StringComparison.Ordinal)
            || !normalized.StartsWith("xl/worksheets/", StringComparison.Ordinal))
        {
            throw new TabularFileException("invalid_xlsx", "A worksheet relationship points outside the workbook.");
        }

        return normalized;
    }

    private static IReadOnlyList<string> ReadSharedStrings(ZipArchive archive)
    {
        var entry = archive.GetEntry("xl/sharedStrings.xml");
        if (entry is null)
        {
            return [];
        }

        var document = LoadXml(entry);
        return document
            .Descendants(SpreadsheetNamespace + "si")
            .Select(item => string.Concat(item.Descendants(SpreadsheetNamespace + "t").Select(text => text.Value)))
            .ToArray();
    }

    private static TabularTable ReadWorksheet(
        XDocument document,
        IReadOnlyList<string> sharedStrings,
        IReadOnlyList<string> sheetNames,
        string sheetName,
        int headerRowNumber,
        CancellationToken cancellationToken)
    {
        var errors = new List<TabularImportError>();
        var parsedRows = new List<TabularRow>();
        var maximumColumn = -1;
        var nextRowNumber = 1;
        var dataRowCount = 0;

        foreach (var row in document.Descendants(SpreadsheetNamespace + "row"))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rowNumber = ParsePositiveIndex((string?)row.Attribute("r"), nextRowNumber);
            nextRowNumber = rowNumber + 1;
            var cells = new Dictionary<int, string>();
            var nextColumnIndex = 0;

            foreach (var cell in row.Elements(SpreadsheetNamespace + "c"))
            {
                var reference = (string?)cell.Attribute("r");
                var columnIndex = ParseCellColumn(reference, nextColumnIndex);
                nextColumnIndex = columnIndex + 1;
                if (columnIndex >= TabularFileLimits.MaximumColumns)
                {
                    AddError(errors, new TabularImportError(
                        $"$.sheet.{sheetName}.row[{rowNumber}]",
                        "too_many_columns",
                        $"Worksheets may contain at most {TabularFileLimits.MaximumColumns} columns.",
                        rowNumber,
                        columnIndex));
                    continue;
                }

                if (cell.Element(SpreadsheetNamespace + "f") is not null)
                {
                    AddError(errors, new TabularImportError(
                        $"$.sheet.{sheetName}.row[{rowNumber}].cell[{reference}]",
                        "formula_requires_value",
                        "Replace formulas with their intended values before importing.",
                        rowNumber,
                        columnIndex));
                    continue;
                }

                var value = ReadCellValue(cell, sharedStrings, rowNumber, columnIndex, errors);
                if (value is not null)
                {
                    cells[columnIndex] = value;
                    maximumColumn = Math.Max(maximumColumn, columnIndex);
                }
            }

            if (cells.Count == 0)
            {
                continue;
            }

            if (rowNumber > headerRowNumber && cells.Values.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            if (rowNumber > headerRowNumber && ++dataRowCount > TabularFileLimits.MaximumRows)
            {
                AddError(errors, new TabularImportError(
                    "$.rows",
                    "too_many_rows",
                    $"XLSX worksheets may contain at most {TabularFileLimits.MaximumRows} data rows.",
                    rowNumber));
                break;
            }

            var values = Enumerable.Repeat(string.Empty, maximumColumn + 1).ToArray();
            foreach (var (columnIndex, value) in cells)
            {
                values[columnIndex] = value;
            }

            parsedRows.Add(new TabularRow(rowNumber, values));
        }

        if (maximumColumn >= 0)
        {
            parsedRows = parsedRows
                .Select(row => new TabularRow(
                    row.RowNumber,
                    row.Values.Concat(Enumerable.Repeat(string.Empty, maximumColumn + 1 - row.Values.Count)).ToArray()))
                .ToList();
        }

        var header = parsedRows.FirstOrDefault(parsedRow => parsedRow.RowNumber == headerRowNumber);
        if (header is null || header.Values.All(string.IsNullOrWhiteSpace))
        {
            errors.Add(new TabularImportError(
                "$.headerRowNumber",
                "header_not_found",
                "The selected worksheet header row does not contain column names.",
                headerRowNumber));
            return new TabularTable("xlsx", sheetNames, sheetName, headerRowNumber, [], [], errors);
        }

        var rows = parsedRows
            .Where(parsedRow => parsedRow.RowNumber > headerRowNumber
                && parsedRow.Values.Any(value => !string.IsNullOrWhiteSpace(value)))
            .ToList();
        return new TabularTable(
            "xlsx",
            sheetNames,
            sheetName,
            headerRowNumber,
            header.Values,
            rows,
            errors);
    }

    private static string? ReadCellValue(
        XElement cell,
        IReadOnlyList<string> sharedStrings,
        int rowNumber,
        int columnIndex,
        List<TabularImportError> errors)
    {
        var type = (string?)cell.Attribute("t");
        var valueElement = cell.Element(SpreadsheetNamespace + "v");
        if (type == "inlineStr")
        {
            return string.Concat(cell.Descendants(SpreadsheetNamespace + "t").Select(text => text.Value));
        }

        if (valueElement is null)
        {
            return string.Empty;
        }

        var value = valueElement.Value;
        if (type == "s")
        {
            if (!int.TryParse(value, out var sharedStringIndex)
                || sharedStringIndex < 0
                || sharedStringIndex >= sharedStrings.Count)
            {
                AddError(errors, new TabularImportError(
                    $"$.sheet.row[{rowNumber}].column[{columnIndex}]",
                    "invalid_shared_string",
                    "The cell references an invalid shared string.",
                    rowNumber,
                    columnIndex));
                return null;
            }

            return sharedStrings[sharedStringIndex];
        }

        if (type == "e")
        {
            AddError(errors, new TabularImportError(
                $"$.sheet.row[{rowNumber}].column[{columnIndex}]",
                "invalid_cell_value",
                "Excel error cells must be replaced with values before importing.",
                rowNumber,
                columnIndex));
            return null;
        }

        if (type is null or "n" or "str" or "b")
        {
            return value;
        }

        AddError(errors, new TabularImportError(
            $"$.sheet.row[{rowNumber}].column[{columnIndex}]",
            "unsupported_cell_type",
            "The worksheet contains an unsupported cell type.",
            rowNumber,
            columnIndex));
        return null;
    }

    private static XDocument LoadRequiredXml(ZipArchive archive, string entryName)
    {
        var entry = archive.GetEntry(entryName)
            ?? throw new TabularFileException("invalid_xlsx", $"The workbook is missing '{entryName}'.");
        return LoadXml(entry);
    }

    private static XDocument LoadXml(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = TabularFileLimits.MaximumExpandedXlsxBytes
        });
        return XDocument.Load(reader, LoadOptions.None);
    }

    private static int ParseCellColumn(string? reference, int fallback)
    {
        if (string.IsNullOrEmpty(reference))
        {
            return fallback;
        }

        var columnIndex = 0;
        var letterCount = 0;
        foreach (var character in reference)
        {
            if (character is >= 'A' and <= 'Z')
            {
                columnIndex = checked(columnIndex * 26 + character - 'A' + 1);
                letterCount++;
                continue;
            }

            if (character is >= 'a' and <= 'z')
            {
                columnIndex = checked(columnIndex * 26 + char.ToUpperInvariant(character) - 'A' + 1);
                letterCount++;
                continue;
            }

            break;
        }

        if (letterCount == 0)
        {
            throw new TabularFileException("invalid_xlsx", "A worksheet cell has an invalid reference.");
        }

        return columnIndex - 1;
    }

    private static int ParsePositiveIndex(string? value, int fallback) =>
        value is null
            ? fallback
            : int.TryParse(value, out var parsed) && parsed is > 0 and <= 1_048_576
                ? parsed
                : throw new TabularFileException("invalid_xlsx", "A worksheet row has an invalid row number.");

    private static void AddError(List<TabularImportError> errors, TabularImportError error)
    {
        if (errors.Count < 100)
        {
            errors.Add(error);
        }
    }

    private static TabularTable EmptyTable(
        TabularImportOptions options,
        IReadOnlyList<TabularImportError> errors,
        IReadOnlyList<string>? sheetNames = null) =>
        new("xlsx", sheetNames ?? [], options.SheetName, options.HeaderRowNumber, [], [], errors);

    private sealed record Worksheet(string Name, string Path);
}
