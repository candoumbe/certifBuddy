using System.Text.Json;
using CertifBuddy.Application.UserCollections;
using CertifBuddy.Domain.UserCollections;
using Microsoft.EntityFrameworkCore;

namespace CertifBuddy.Infrastructure.Users;

public sealed class SqlPersonalDeckRepository(UserDataContext context) : IPersonalDeckRepository
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public async Task AddAsync(PersonalDeck deck, CancellationToken cancellationToken)
    {
        context.PersonalDecks.Add(ToStorage(deck));
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PersonalDeckSummary>> ListByOwnerAsync(
        string ownerId,
        CancellationToken cancellationToken)
    {
        var records = await context.PersonalDecks
            .AsNoTracking()
            .Where(deck => deck.OwnerId == ownerId)
            .ToListAsync(cancellationToken);

        return records
            .OrderByDescending(deck => deck.UpdatedAtUtc)
            .Select(deck => new PersonalDeckSummary(
                deck.Id,
                deck.Title,
                ParseStatus(deck.Status),
                deck.CardCount,
                deck.CreatedAtUtc,
                deck.UpdatedAtUtc))
            .ToArray();
    }

    public async Task<PersonalDeck?> GetByIdAsync(
        string ownerId,
        Guid deckId,
        CancellationToken cancellationToken)
    {
        var record = await context.PersonalDecks
            .AsNoTracking()
            .SingleOrDefaultAsync(
                deck => deck.OwnerId == ownerId && deck.Id == deckId,
                cancellationToken);

        return record is null ? null : FromStorage(record);
    }

    public async Task SaveAsync(PersonalDeck deck, CancellationToken cancellationToken)
    {
        var record = await context.PersonalDecks
            .SingleOrDefaultAsync(
                item => item.OwnerId == deck.OwnerId && item.Id == deck.Id,
                cancellationToken);
        if (record is null)
        {
            throw new InvalidOperationException("The personal deck no longer exists.");
        }

        Apply(deck, record);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(
        string ownerId,
        Guid deckId,
        CancellationToken cancellationToken)
    {
        var record = await context.PersonalDecks
            .SingleOrDefaultAsync(
                deck => deck.OwnerId == ownerId && deck.Id == deckId,
                cancellationToken);
        if (record is null)
        {
            return false;
        }

        context.PersonalDecks.Remove(record);
        await context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static PersonalDeckStorage ToStorage(PersonalDeck deck)
    {
        var record = new PersonalDeckStorage();
        Apply(deck, record);
        return record;
    }

    private static void Apply(PersonalDeck deck, PersonalDeckStorage record)
    {
        record.Id = deck.Id;
        record.OwnerId = deck.OwnerId;
        record.Title = deck.Title;
        record.Status = deck.Status.ToString();
        record.CardCount = deck.Cards.Count;
        record.CardsJson = JsonSerializer.Serialize(deck.Cards, SerializerOptions);
        record.CreatedAtUtc = deck.CreatedAtUtc;
        record.UpdatedAtUtc = deck.UpdatedAtUtc;
    }

    private static PersonalDeck FromStorage(PersonalDeckStorage record)
    {
        var cards = JsonSerializer.Deserialize<List<DeckCard>>(record.CardsJson, SerializerOptions)
            ?? throw new InvalidOperationException($"Stored cards for deck '{record.Id}' are invalid.");

        return new PersonalDeck(
            record.Id,
            record.OwnerId,
            record.Title,
            ParseStatus(record.Status),
            cards,
            record.CreatedAtUtc,
            record.UpdatedAtUtc);
    }

    private static PersonalDeckStatus ParseStatus(string status) =>
        Enum.TryParse<PersonalDeckStatus>(status, ignoreCase: false, out var parsed)
            ? parsed
            : throw new InvalidOperationException($"Stored deck status '{status}' is invalid.");
}
