using System.Text.Json.Serialization;

namespace CertifBuddy.Core;

public sealed record DeckV2(
    string Uid,
    string Title,
    string? Language,
    IReadOnlyList<DeckCardV2> Cards);

public sealed record DeckCardV2(
    string Uid,
    string? Instructions,
    string? Question,
    string? Answer,
    IReadOnlyList<DeckElementV2> Elements,
    IReadOnlyList<string> Tags);

public enum DeckSection
{
    Question,
    Answer
}

public enum DeckElementKind
{
    Image,
    Checkbox,
    Radio,
    Select
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$kind")]
[JsonDerivedType(typeof(DeckImageV2), "image")]
[JsonDerivedType(typeof(DeckCheckboxV2), "checkbox")]
[JsonDerivedType(typeof(DeckChoiceControlV2), "choice")]
public abstract record DeckElementV2(string Id, DeckElementKind Kind, DeckSection Section);

public sealed record DeckImageV2(
    string Id,
    DeckSection Section,
    string AssetName,
    string? Alt,
    byte[] ImageData)
    : DeckElementV2(Id, DeckElementKind.Image, Section);

public sealed record DeckCheckboxV2(
    string Id,
    string Label,
    bool? Expected)
    : DeckElementV2(Id, DeckElementKind.Checkbox, DeckSection.Question);

public sealed record DeckOptionV2(string Id, string Label);

public enum DeckRadioLayout
{
    Stacked,
    Inline
}

public sealed record DeckChoiceControlV2(
    string Id,
    DeckElementKind Kind,
    string? Label,
    IReadOnlyList<DeckOptionV2> Options,
    string? Expected,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    DeckRadioLayout Layout = DeckRadioLayout.Stacked)
    : DeckElementV2(Id, Kind, DeckSection.Question);

public sealed class DeckSourceException : Exception
{
    public DeckSourceException(string path, int? line, string detail,
        string code = "YAML_STRUCTURE_INVALID", int? column = null)
        : base(FormatMessage(path, line, detail))
    {
        Path = path;
        Line = line;
        Detail = detail;
        DeckDiagnostics.Attach(this, new DeckDiagnostic("error", code, detail, path, line, column));
    }

    public string Path { get; }

    public int? Line { get; }

    public string Detail { get; }

    private static string FormatMessage(string path, int? line, string detail) =>
        line is { } lineNumber
            ? $"{path}, ligne {lineNumber}: {detail}"
            : $"{path}: {detail}";
}
