using System.Text.Json;
using CertifBuddy.Domain.UserCollections;

namespace CertifBuddy.Application.UserCollections;

public sealed class TabularDeckImportService(
    TabularSourceReader sourceReader,
    DeckJsonV1Parser jsonParser)
{
    private const int MaximumErrors = 100;

    public TabularDeckPreview Preview(
        Stream stream,
        string fileName,
        TabularImportOptions options,
        CancellationToken cancellationToken = default)
    {
        var table = sourceReader.Read(stream, fileName, options, cancellationToken);
        return new TabularDeckPreview(
            table.Format,
            table.SheetNames,
            table.SheetName,
            table.HeaderRowNumber,
            table.Headers.Select((name, index) => new TabularColumn(index, name)).ToArray(),
            table.Rows
                .Take(TabularFileLimits.MaximumPreviewRows)
                .Select(row => new TabularPreviewRow(row.RowNumber, row.Values))
                .ToArray(),
            table.Rows.Count,
            table.Errors);
    }

    public TabularDeckImportResult Import(
        Stream stream,
        string fileName,
        string ownerId,
        string title,
        TabularImportOptions options,
        TabularDeckColumnMapping mapping,
        CancellationToken cancellationToken = default)
    {
        var table = sourceReader.Read(stream, fileName, options, cancellationToken);
        var errors = table.Errors.ToList();
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        if (table.Format == "xlsx" && table.SheetNames.Count > 1 && table.SheetName is null)
        {
            return Invalid([
                new TabularImportError("$.sheetName", "sheet_required", "Select a worksheet before importing.")
            ]);
        }

        ValidateMapping(mapping, table.Headers.Count, errors);
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        if (table.Rows.Count == 0)
        {
            return Invalid([
                new TabularImportError("$.rows", "empty_data", "The selected table contains no data rows.")
            ]);
        }

        using var documentStream = new MemoryStream();
        var rowNumbers = new List<int>(table.Rows.Count);
        using (var writer = new Utf8JsonWriter(documentStream))
        {
            writer.WriteStartObject();
            writer.WriteString("format", "certif-buddy");
            writer.WriteNumber("schemaVersion", 1);
            writer.WriteString("title", title);
            writer.WriteStartArray("cards");

            foreach (var row in table.Rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                rowNumbers.Add(row.RowNumber);
                WriteCard(writer, row, mapping, table, fileName, errors);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        documentStream.Position = 0;
        using var document = JsonDocument.Parse(documentStream);
        var parsed = jsonParser.Parse(document.RootElement, ownerId);
        foreach (var error in parsed.Errors)
        {
            var rowNumber = FindCardRow(error.Path, rowNumbers);
            var path = rowNumber is null
                ? error.Path
                : $"$.rows[{rowNumber}]{error.Path[(error.Path.IndexOf(']', StringComparison.Ordinal) + 1)..]}";
            AddError(errors, new TabularImportError(
                path,
                error.Code,
                error.Message,
                rowNumber,
                FindColumnIndex(error.Path, mapping)));
        }

        return errors.Count > 0 || parsed.Deck is null
            ? Invalid(errors)
            : new TabularDeckImportResult(parsed.Deck, []);
    }

    private static void ValidateMapping(
        TabularDeckColumnMapping mapping,
        int columnCount,
        List<TabularImportError> errors)
    {
        ValidateColumn(mapping.FrontColumnIndex, "frontColumnIndex", columnCount, required: true, errors);
        ValidateColumn(mapping.BackColumnIndex, "backColumnIndex", columnCount, required: false, errors);
        ValidateColumn(mapping.TypeColumnIndex, "typeColumnIndex", columnCount, required: false, errors);
        ValidateColumn(mapping.ChoicesColumnIndex, "choicesColumnIndex", columnCount, required: false, errors);
        ValidateColumn(mapping.CorrectChoiceIdsColumnIndex, "correctChoiceIdsColumnIndex", columnCount, required: false, errors);
        ValidateColumn(mapping.ExplanationColumnIndex, "explanationColumnIndex", columnCount, required: false, errors);
        ValidateColumn(mapping.LanguageColumnIndex, "languageColumnIndex", columnCount, required: false, errors);
        ValidateColumn(mapping.TagsColumnIndex, "tagsColumnIndex", columnCount, required: false, errors);

        if (mapping.LanguageColumnIndex is null && string.IsNullOrWhiteSpace(mapping.DefaultLanguage))
        {
            AddError(errors, new TabularImportError(
                "$.mapping.defaultLanguage",
                "required_default_language",
                "Provide a default language when no language column is mapped."));
        }
    }

    private static void ValidateColumn(
        int? columnIndex,
        string propertyName,
        int columnCount,
        bool required,
        List<TabularImportError> errors)
    {
        if (columnIndex is null)
        {
            if (required)
            {
                AddError(errors, new TabularImportError(
                    $"$.mapping.{propertyName}",
                    "required_mapping",
                    $"{propertyName} is required."));
            }

            return;
        }

        if (columnIndex < 0 || columnIndex >= columnCount)
        {
            AddError(errors, new TabularImportError(
                $"$.mapping.{propertyName}",
                "invalid_mapping",
                $"{propertyName} must refer to a column in the selected table.",
                ColumnIndex: columnIndex));
        }
    }

    private static void WriteCard(
        Utf8JsonWriter writer,
        TabularRow row,
        TabularDeckColumnMapping mapping,
        TabularTable table,
        string fileName,
        List<TabularImportError> errors)
    {
        var type = GetValue(row, mapping.TypeColumnIndex);
        type = string.IsNullOrWhiteSpace(type) ? "basic" : type.Trim();
        var back = GetValue(row, mapping.BackColumnIndex);
        var language = GetValue(row, mapping.LanguageColumnIndex);
        if (string.IsNullOrWhiteSpace(language))
        {
            language = mapping.DefaultLanguage;
        }

        writer.WriteStartObject();
        writer.WriteString("type", type);
        writer.WriteString("front", GetValue(row, mapping.FrontColumnIndex));
        writer.WritePropertyName("back");
        if (type == "mcq" && string.IsNullOrWhiteSpace(back))
        {
            writer.WriteNullValue();
        }
        else if (mapping.BackColumnIndex is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteStringValue(back);
        }

        WriteJsonArrayCell(writer, "choices", row, mapping.ChoicesColumnIndex, errors);
        WriteJsonArrayCell(writer, "correctChoiceIds", row, mapping.CorrectChoiceIdsColumnIndex, errors);

        var explanation = GetValue(row, mapping.ExplanationColumnIndex);
        if (string.IsNullOrWhiteSpace(explanation))
        {
            writer.WriteNull("explanation");
        }
        else
        {
            writer.WriteString("explanation", explanation);
        }

        if (language is null)
        {
            writer.WriteNull("language");
        }
        else
        {
            writer.WriteString("language", language);
        }

        WriteJsonArrayCell(writer, "tags", row, mapping.TagsColumnIndex, errors);
        writer.WriteStartObject("provenance");
        writer.WriteString("sourceName", Path.GetFileName(fileName));
        writer.WriteString(
            "locator",
            table.Format == "xlsx"
                ? $"{table.SheetName}!row {row.RowNumber}"
                : $"row {row.RowNumber}");
        writer.WriteNull("excerpt");
        writer.WriteString("answerOrigin", "source");
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void WriteJsonArrayCell(
        Utf8JsonWriter writer,
        string propertyName,
        TabularRow row,
        int? columnIndex,
        List<TabularImportError> errors)
    {
        var value = GetValue(row, columnIndex);
        writer.WritePropertyName(propertyName);
        if (string.IsNullOrWhiteSpace(value))
        {
            writer.WriteStartArray();
            writer.WriteEndArray();
            return;
        }

        try
        {
            using var parsed = JsonDocument.Parse(value);
            if (parsed.RootElement.ValueKind != JsonValueKind.Array)
            {
                throw new JsonException("The cell value must be a JSON array.");
            }

            parsed.RootElement.WriteTo(writer);
        }
        catch (JsonException)
        {
            AddError(errors, new TabularImportError(
                $"$.rows[{row.RowNumber}].{propertyName}",
                "invalid_json_cell",
                $"{propertyName} cells must contain a JSON array.",
                row.RowNumber,
                columnIndex));
            writer.WriteStartArray();
            writer.WriteEndArray();
        }
    }

    private static string GetValue(TabularRow row, int? columnIndex) =>
        columnIndex is >= 0 && columnIndex < row.Values.Count
            ? row.Values[columnIndex.Value]
            : string.Empty;

    private static int? FindCardRow(string path, IReadOnlyList<int> rowNumbers)
    {
        const string cardsPrefix = "$.cards[";
        if (!path.StartsWith(cardsPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var end = path.IndexOf(']', cardsPrefix.Length);
        return end > cardsPrefix.Length
            && int.TryParse(path.AsSpan(cardsPrefix.Length, end - cardsPrefix.Length), out var cardIndex)
            && cardIndex >= 0
            && cardIndex < rowNumbers.Count
                ? rowNumbers[cardIndex]
                : null;
    }

    private static int? FindColumnIndex(string path, TabularDeckColumnMapping mapping)
    {
        var cardEnd = path.IndexOf("].", StringComparison.Ordinal);
        if (cardEnd < 0)
        {
            return null;
        }

        var propertyStart = cardEnd + 2;
        var propertyEnd = path.IndexOfAny(['.', '['], propertyStart);
        if (propertyEnd < 0)
        {
            propertyEnd = path.Length;
        }

        var propertyName = path[propertyStart..propertyEnd];
        return propertyName switch
        {
            "front" => mapping.FrontColumnIndex,
            "back" => mapping.BackColumnIndex,
            "type" => mapping.TypeColumnIndex,
            "choices" => mapping.ChoicesColumnIndex,
            "correctChoiceIds" => mapping.CorrectChoiceIdsColumnIndex,
            "explanation" => mapping.ExplanationColumnIndex,
            "language" => mapping.LanguageColumnIndex,
            "tags" => mapping.TagsColumnIndex,
            _ => null
        };
    }

    private static void AddError(List<TabularImportError> errors, TabularImportError error)
    {
        if (errors.Count < MaximumErrors)
        {
            errors.Add(error);
        }
    }

    private static TabularDeckImportResult Invalid(IReadOnlyList<TabularImportError> errors) =>
        new(null, errors);
}
