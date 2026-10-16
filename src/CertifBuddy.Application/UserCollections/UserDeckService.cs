using System.Text.Json;
using CertifBuddy.Domain.UserCollections;

namespace CertifBuddy.Application.UserCollections;

public sealed class UserDeckService(
    DeckJsonV1Parser parser,
    TabularDeckImportService tabularImportService,
    IPersonalDeckRepository repository,
    TimeProvider timeProvider)
{
    public Task<TabularDeckPreview> PreviewTabularAsync(
        Stream stream,
        string fileName,
        TabularImportOptions options,
        CancellationToken cancellationToken) =>
        Task.FromResult(tabularImportService.Preview(stream, fileName, options, cancellationToken));

    public async Task<TabularDeckImportResult> ImportTabularAsync(
        Stream stream,
        string fileName,
        string ownerId,
        string title,
        TabularImportOptions options,
        TabularDeckColumnMapping mapping,
        CancellationToken cancellationToken)
    {
        var result = tabularImportService.Import(
            stream,
            fileName,
            ownerId,
            title,
            options,
            mapping,
            cancellationToken);
        if (result.Deck is not null)
        {
            await repository.AddAsync(result.Deck, cancellationToken);
        }

        return result;
    }

    public async Task<DeckImportResult> ImportAsync(
        JsonElement root,
        string ownerId,
        CancellationToken cancellationToken)
    {
        var result = parser.Parse(root, ownerId);
        if (result.Deck is not null)
        {
            await repository.AddAsync(result.Deck, cancellationToken);
        }

        return result;
    }

    public Task<IReadOnlyList<PersonalDeckSummary>> ListAsync(
        string ownerId,
        CancellationToken cancellationToken) =>
        repository.ListByOwnerAsync(ownerId, cancellationToken);

    public Task<PersonalDeck?> GetAsync(
        string ownerId,
        Guid deckId,
        CancellationToken cancellationToken) =>
        repository.GetByIdAsync(ownerId, deckId, cancellationToken);

    public async Task<DeckConfirmationResult?> ConfirmAsync(
        string ownerId,
        Guid deckId,
        IReadOnlyCollection<Guid> approvedCardIds,
        IReadOnlyCollection<Guid> excludedCardIds,
        CancellationToken cancellationToken)
    {
        var deck = await repository.GetByIdAsync(ownerId, deckId, cancellationToken);
        if (deck is null)
        {
            return null;
        }

        var result = deck.Confirm(approvedCardIds, excludedCardIds, timeProvider.GetUtcNow());
        if (result.Succeeded)
        {
            await repository.SaveAsync(deck, cancellationToken);
        }

        return result;
    }

    public async Task<string?> ExportAsync(
        string ownerId,
        Guid deckId,
        CancellationToken cancellationToken)
    {
        var deck = await repository.GetByIdAsync(ownerId, deckId, cancellationToken);
        return deck is { Status: PersonalDeckStatus.Confirmed }
            ? DeckJsonV1Exporter.Export(deck)
            : null;
    }

    public Task<bool> DeleteAsync(
        string ownerId,
        Guid deckId,
        CancellationToken cancellationToken) =>
        repository.DeleteAsync(ownerId, deckId, cancellationToken);
}
