using System.Text;

namespace CertifBuddy.Application.UserCollections;

public sealed class CsvTableReader
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public TabularTable Read(
        Stream stream,
        TabularImportOptions options,
        CancellationToken cancellationToken = default)
    {
        var errors = new List<TabularImportError>();
        if (options.Delimiter is not (',' or ';' or '\t' or '|'))
        {
            return EmptyTable(errors:
            [
                new TabularImportError(
                    "$.delimiter",
                    "invalid_delimiter",
                    "Choose comma, semicolon, tab, or vertical bar as the CSV delimiter.")
            ]);
        }

        if (!IsValidHeaderRowNumber(options.HeaderRowNumber))
        {
            return EmptyTable(errors:
            [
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
            return EmptyTable(errors:
            [
                new TabularImportError("$file", exception.Code, exception.Message)
            ]);
        }

        string text;
        try
        {
            text = StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return EmptyTable(errors:
            [
                new TabularImportError("$file", "invalid_encoding", "CSV files must use UTF-8 encoding.")
            ]);
        }

        if (text.StartsWith('\uFEFF'))
        {
            text = text[1..];
        }

        var records = ParseRecords(
            text,
            options.Delimiter.Value,
            options.HeaderRowNumber,
            cancellationToken,
            errors);
        if (errors.Count > 0)
        {
            return new TabularTable("csv", [], null, options.HeaderRowNumber, [], [], errors);
        }

        var header = records.FirstOrDefault(record => record.RowNumber == options.HeaderRowNumber);
        if (header is null || header.Values.All(string.IsNullOrWhiteSpace))
        {
            errors.Add(new TabularImportError(
                "$.headerRowNumber",
                "header_not_found",
                "The selected CSV header row does not contain column names.",
                options.HeaderRowNumber));
            return new TabularTable("csv", [], null, options.HeaderRowNumber, [], [], errors);
        }

        var rows = records
            .Where(record => record.RowNumber > options.HeaderRowNumber
                && record.Values.Any(value => !string.IsNullOrWhiteSpace(value)))
            .Select(record => new TabularRow(record.RowNumber, record.Values))
            .ToList();

        return new TabularTable(
            "csv",
            [],
            null,
            options.HeaderRowNumber,
            header.Values,
            rows,
            errors);
    }

    private static List<CsvRecord> ParseRecords(
        string text,
        char delimiter,
        int headerRowNumber,
        CancellationToken cancellationToken,
        List<TabularImportError> errors)
    {
        var records = new List<CsvRecord>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var afterQuote = false;
        var lineNumber = 1;
        var recordStartLine = 1;
        var dataRowCount = 0;

        for (var index = 0; index < text.Length; index++)
        {
            if ((index & 0x3FFF) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var character = text[index];
            if (inQuotes)
            {
                if (character == '"')
                {
                    if (index + 1 < text.Length && text[index + 1] == '"')
                    {
                        field.Append('"');
                        index++;
                    }
                    else
                    {
                        inQuotes = false;
                        afterQuote = true;
                    }
                }
                else
                {
                    field.Append(character);
                    if (character == '\r')
                    {
                        if (index + 1 < text.Length && text[index + 1] == '\n')
                        {
                            field.Append('\n');
                            index++;
                        }

                        lineNumber++;
                    }
                    else if (character == '\n')
                    {
                        lineNumber++;
                    }
                }

                continue;
            }

            if (afterQuote)
            {
                if (character == delimiter)
                {
                    FinishField(fields, field);
                    if (fields.Count >= TabularFileLimits.MaximumColumns)
                    {
                        errors.Add(new TabularImportError(
                            "$file",
                            "too_many_columns",
                            $"CSV files may contain at most {TabularFileLimits.MaximumColumns} columns.",
                            recordStartLine));
                        return records;
                    }

                    afterQuote = false;
                    continue;
                }

                if (character is ' ' or '\t')
                {
                    continue;
                }

                if (IsNewline(character))
                {
                    FinishField(fields, field);
                    if (!FinishRecord(records, fields, recordStartLine, headerRowNumber, ref dataRowCount, errors))
                    {
                        return records;
                    }

                    lineNumber = ConsumeNewline(lineNumber);
                    if (character == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
                    {
                        index++;
                    }

                    recordStartLine = lineNumber;
                    afterQuote = false;
                    continue;
                }

                errors.Add(new TabularImportError(
                    "$file",
                    "malformed_csv",
                    "Unexpected content after a quoted CSV field.",
                    recordStartLine));
                return records;
            }

            if (character == '"' && field.Length == 0)
            {
                inQuotes = true;
                continue;
            }

            if (character == delimiter)
            {
                FinishField(fields, field);
                if (fields.Count >= TabularFileLimits.MaximumColumns)
                {
                    errors.Add(new TabularImportError(
                        "$file",
                        "too_many_columns",
                        $"CSV files may contain at most {TabularFileLimits.MaximumColumns} columns.",
                        recordStartLine));
                    return records;
                }

                continue;
            }

            if (IsNewline(character))
            {
                FinishField(fields, field);
                if (!FinishRecord(records, fields, recordStartLine, headerRowNumber, ref dataRowCount, errors))
                {
                    return records;
                }

                lineNumber = ConsumeNewline(lineNumber);
                if (character == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
                {
                    index++;
                }

                recordStartLine = lineNumber;
                continue;
            }

            if (character == '"')
            {
                errors.Add(new TabularImportError(
                    "$file",
                    "malformed_csv",
                    "A quote may only begin at the start of a CSV field.",
                    recordStartLine));
                return records;
            }

            field.Append(character);
        }

        if (inQuotes)
        {
            errors.Add(new TabularImportError(
                "$file",
                "malformed_csv",
                "A quoted CSV field was not closed.",
                recordStartLine));
            return records;
        }

        if (afterQuote || field.Length > 0 || fields.Count > 0)
        {
            FinishField(fields, field);
            FinishRecord(records, fields, recordStartLine, headerRowNumber, ref dataRowCount, errors);
        }

        return records;
    }

    private static void FinishField(List<string> fields, StringBuilder field)
    {
        fields.Add(field.ToString());
        field.Clear();
    }

    private static bool FinishRecord(
        List<CsvRecord> records,
        List<string> fields,
        int rowNumber,
        int headerRowNumber,
        ref int dataRowCount,
        List<TabularImportError> errors)
    {
        var values = fields.ToArray();
        var hasValues = values.Any(value => !string.IsNullOrWhiteSpace(value));
        if (hasValues && rowNumber > headerRowNumber && ++dataRowCount > TabularFileLimits.MaximumRows)
        {
            errors.Add(new TabularImportError(
                "$.rows",
                "too_many_rows",
                $"CSV files may contain at most {TabularFileLimits.MaximumRows} data rows.",
                rowNumber));
            fields.Clear();
            return false;
        }

        if (hasValues)
        {
            records.Add(new CsvRecord(rowNumber, values));
        }

        fields.Clear();
        return true;
    }

    private static bool IsNewline(char character) => character is '\r' or '\n';

    private static int ConsumeNewline(int lineNumber) => lineNumber + 1;

    private static bool IsValidHeaderRowNumber(int rowNumber) =>
        rowNumber is >= 1 and <= TabularFileLimits.MaximumHeaderRowNumber;

    private static TabularTable EmptyTable(IReadOnlyList<TabularImportError> errors) =>
        new("csv", [], null, 1, [], [], errors);

    private sealed record CsvRecord(int RowNumber, IReadOnlyList<string> Values);
}
