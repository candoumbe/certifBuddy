using CertifBuddy.Domain.UserCollections;

namespace CertifBuddy.Application.UserCollections;

public interface IPersonalDeckRepository
{
    Task AddAsync(PersonalDeck deck, CancellationToken cancellationToken);

    Task<IReadOnlyList<PersonalDeckSummary>> ListByOwnerAsync(
        string ownerId,
        CancellationToken cancellationToken);

    Task<PersonalDeck?> GetByIdAsync(
        string ownerId,
        Guid deckId,
        CancellationToken cancellationToken);

    Task SaveAsync(PersonalDeck deck, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(string ownerId, Guid deckId, CancellationToken cancellationToken);
}

public sealed record PersonalDeckSummary(
    Guid Id,
    string Title,
    PersonalDeckStatus Status,
    int CardCount,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);
