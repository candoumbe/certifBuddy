using CertifBuddy.Domain.UserCollections;

namespace CertifBuddy.Application.UserCollections;

public sealed record DeckImportError(string Path, string Code, string Message);

public sealed record DeckImportResult(
    PersonalDeck? Deck,
    IReadOnlyList<DeckImportError> Errors)
{
    public bool IsValid => Deck is not null && Errors.Count == 0;
}
