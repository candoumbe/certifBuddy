namespace CertifBuddy.Domain.UserCollections;

public sealed record DeckCard(
    Guid Id,
    string Type,
    string Front,
    string? Back,
    IReadOnlyList<DeckChoice> Choices,
    IReadOnlyList<string> CorrectChoiceIds,
    string? Explanation,
    string Language,
    IReadOnlyList<string> Tags,
    DeckCardProvenance? Provenance,
    bool IsIncluded,
    bool IsApproved)
{
    public bool IsComplete =>
        Type switch
        {
            "basic" => !string.IsNullOrWhiteSpace(Front)
                && !string.IsNullOrWhiteSpace(Back)
                && Choices.Count == 0
                && CorrectChoiceIds.Count == 0,
            "mcq" => !string.IsNullOrWhiteSpace(Front)
                && Back is null
                && Choices.Count >= 2
                && CorrectChoiceIds.Count > 0
                && Choices.Select(choice => choice.Id).Distinct(StringComparer.Ordinal).Count() == Choices.Count
                && CorrectChoiceIds.Distinct(StringComparer.Ordinal).Count() == CorrectChoiceIds.Count
                && CorrectChoiceIds.All(correctChoiceId =>
                    Choices.Any(choice => choice.Id == correctChoiceId)),
            _ => false
        };
}

public sealed record DeckChoice(string Id, string Text);

public sealed record DeckCardProvenance(
    string? SourceName,
    string? Locator,
    string? Excerpt,
    string? AnswerOrigin);
