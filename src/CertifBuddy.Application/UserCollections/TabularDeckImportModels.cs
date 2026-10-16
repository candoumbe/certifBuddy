using CertifBuddy.Domain.UserCollections;
using System.Text.Json.Serialization;

namespace CertifBuddy.Application.UserCollections;

public sealed record TabularImportOptions(
    char? Delimiter = null,
    string? SheetName = null,
    int HeaderRowNumber = 1);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TabularDeckColumnMapping(
    int? FrontColumnIndex,
    int? BackColumnIndex,
    int? TypeColumnIndex,
    int? ChoicesColumnIndex,
    int? CorrectChoiceIdsColumnIndex,
    int? ExplanationColumnIndex,
    int? LanguageColumnIndex,
    int? TagsColumnIndex,
    string? DefaultLanguage);

public sealed record TabularImportError(
    string Path,
    string Code,
    string Message,
    int? RowNumber = null,
    int? ColumnIndex = null);

public sealed record TabularRow(int RowNumber, IReadOnlyList<string> Values);

public sealed record TabularTable(
    string Format,
    IReadOnlyList<string> SheetNames,
    string? SheetName,
    int HeaderRowNumber,
    IReadOnlyList<string> Headers,
    IReadOnlyList<TabularRow> Rows,
    IReadOnlyList<TabularImportError> Errors);

public sealed record TabularDeckPreview(
    string Format,
    IReadOnlyList<string> SheetNames,
    string? SheetName,
    int HeaderRowNumber,
    IReadOnlyList<TabularColumn> Columns,
    IReadOnlyList<TabularPreviewRow> SampleRows,
    int DataRowCount,
    IReadOnlyList<TabularImportError> Errors);

public sealed record TabularColumn(int Index, string Name);

public sealed record TabularPreviewRow(int RowNumber, IReadOnlyList<string> Values);

public sealed record TabularDeckImportResult(
    PersonalDeck? Deck,
    IReadOnlyList<TabularImportError> Errors)
{
    public bool IsValid => Deck is not null && Errors.Count == 0;
}
