using System.Text;
using System.Text.Json;
using CertifBuddy.Application.UserCollections;
using CertifBuddy.Domain.UserCollections;
using CertifBuddy.Infrastructure.Users;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CertifBuddy.Api.Tests;

public sealed class UserDeckServiceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task UserDeckServicePersistsAndScopesDecksByOwnerAcrossContexts()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = CreateOptions(connection);
        Guid deckId;

        await using (var context = new UserDataContext(options))
        {
            await context.Database.MigrateAsync();
            var service = CreateService(context);
            var imported = await ImportAsync(service, "user-a", ValidDocument);
            Assert.True(imported.IsValid);
            deckId = imported.Deck!.Id;
        }

        await using (var context = new UserDataContext(options))
        {
            var service = CreateService(context);
            var ownerDecks = await service.ListAsync("user-a", default);
            var otherOwnerDecks = await service.ListAsync("user-b", default);
            var ownerDeck = await service.GetAsync("user-a", deckId, default);
            var otherOwnerDeck = await service.GetAsync("user-b", deckId, default);

            Assert.Single(ownerDecks);
            Assert.Equal("Cloud fundamentals", ownerDecks[0].Title);
            Assert.Equal(2, ownerDecks[0].CardCount);
            Assert.Empty(otherOwnerDecks);
            Assert.NotNull(ownerDeck);
            Assert.Equal("A physically separate location.", ownerDeck.Cards[0].Back);
            Assert.Null(otherOwnerDeck);
            Assert.False(await service.DeleteAsync("user-b", deckId, default));
        }

        await using (var context = new UserDataContext(options))
        {
            var stillOwned = await CreateService(context).GetAsync("user-a", deckId, default);
            Assert.NotNull(stillOwned);
        }
    }

    [Fact]
    public async Task SqlPersonalDeckRepositoryRoundTripsAndDeletesOwnerScopedDecks()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = CreateOptions(connection);
        var deck = CreateDraft("repository-user");

        await using (var context = new UserDataContext(options))
        {
            await context.Database.MigrateAsync();
            var repository = new SqlPersonalDeckRepository(context);
            await repository.AddAsync(deck, default);

            Assert.Single(await repository.ListByOwnerAsync("repository-user", default));
            Assert.Empty(await repository.ListByOwnerAsync("other-user", default));
            Assert.Null(await repository.GetByIdAsync("other-user", deck.Id, default));
            Assert.NotNull(await repository.GetByIdAsync("repository-user", deck.Id, default));
        }

        var confirmation = deck.Confirm(deck.Cards.Select(card => card.Id).ToArray(), [], Now);
        Assert.True(confirmation.Succeeded);

        await using (var context = new UserDataContext(options))
        {
            var repository = new SqlPersonalDeckRepository(context);
            await repository.SaveAsync(deck, default);
            var persisted = await repository.GetByIdAsync("repository-user", deck.Id, default);
            Assert.NotNull(persisted);
            Assert.Equal(PersonalDeckStatus.Confirmed, persisted.Status);
            Assert.True(persisted.Cards.All(card => card.IsApproved));
            Assert.False(await repository.DeleteAsync("other-user", deck.Id, default));
            Assert.True(await repository.DeleteAsync("repository-user", deck.Id, default));
            Assert.Null(await repository.GetByIdAsync("repository-user", deck.Id, default));
        }
    }

    [Fact]
    public async Task UserDeckServiceDoesNotPersistInvalidImport()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = CreateOptions(connection);

        await using var context = new UserDataContext(options);
        await context.Database.MigrateAsync();
        var service = CreateService(context);
        var result = await ImportAsync(
            service,
            "user-a",
            ValidDocument.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 99", StringComparison.Ordinal));

        Assert.False(result.IsValid);
        Assert.Empty(await service.ListAsync("user-a", default));
    }

    [Fact]
    public async Task UserDeckServiceDoesNotPersistPartialTabularImport()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = CreateOptions(connection);

        await using var context = new UserDataContext(options);
        await context.Database.MigrateAsync();
        var service = CreateService(context);
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(
            "Question,Answer\nValid question,Valid answer\nMissing answer,\n"));

        var result = await service.ImportTabularAsync(
            stream,
            "cards.csv",
            "user-a",
            "Imported cards",
            new TabularImportOptions(','),
            new TabularDeckColumnMapping(0, 1, null, null, null, null, null, null, "en"),
            default);

        Assert.False(result.IsValid);
        Assert.Null(result.Deck);
        Assert.Empty(await service.ListAsync("user-a", default));
    }

    [Fact]
    public async Task UserDeckServiceConfirmsAndExportsOnlyIncludedCards()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = CreateOptions(connection);
        Guid deckId;
        Guid includedCardId;
        Guid excludedCardId;

        await using (var context = new UserDataContext(options))
        {
            await context.Database.MigrateAsync();
            var service = CreateService(context);
            var import = await ImportAsync(service, "user-a", ValidDocument);
            Assert.True(import.IsValid);
            var draft = import.Deck!;
            deckId = draft.Id;
            includedCardId = draft.Cards[0].Id;
            excludedCardId = draft.Cards[1].Id;

            Assert.Null(await service.ExportAsync("user-a", deckId, default));
            var confirmation = await service.ConfirmAsync(
                "user-a",
                deckId,
                [includedCardId],
                [excludedCardId],
                default);

            Assert.NotNull(confirmation);
            Assert.True(confirmation.Succeeded);
        }

        string exportedJson;
        await using (var context = new UserDataContext(options))
        {
            var service = CreateService(context);
            var confirmedDeck = await service.GetAsync("user-a", deckId, default);
            Assert.NotNull(confirmedDeck);
            Assert.Equal(PersonalDeckStatus.Confirmed, confirmedDeck.Status);
            Assert.True(confirmedDeck.Cards[0].IsApproved);
            Assert.True(confirmedDeck.Cards[0].IsIncluded);
            Assert.False(confirmedDeck.Cards[1].IsIncluded);
            Assert.False(confirmedDeck.Cards[1].IsApproved);

            exportedJson = await service.ExportAsync("user-a", deckId, default)
                ?? throw new Xunit.Sdk.XunitException("Confirmed deck should be exportable.");
            Assert.Null(await service.ExportAsync("user-b", deckId, default));
        }

        using var exported = JsonDocument.Parse(exportedJson);
        var root = exported.RootElement;
        Assert.Equal("certif-buddy", root.GetProperty("format").GetString());
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.False(root.TryGetProperty("ownerId", out _));
        Assert.False(root.TryGetProperty("progress", out _));
        var exportedCards = root.GetProperty("cards");
        Assert.Single(exportedCards.EnumerateArray());
        var exportedCard = exportedCards[0];
        Assert.Equal("basic", exportedCard.GetProperty("type").GetString());
        Assert.Equal("What is an availability zone?", exportedCard.GetProperty("front").GetString());
        Assert.False(exportedCard.TryGetProperty("id", out _));
        Assert.False(exportedCard.TryGetProperty("isApproved", out _));

        var reimport = Parse(exportedJson, "user-b");
        Assert.True(reimport.IsValid);
        Assert.NotEqual(includedCardId, reimport.Deck!.Cards[0].Id);
        Assert.Equal("user-b", reimport.Deck.OwnerId);
        Assert.False(reimport.Deck.Cards[0].IsApproved);
    }

    [Fact]
    public async Task PersonalDeckConfirmRejectsInvalidSelectionsAndRepeatConfirmation()
    {
        var deck = CreateDraft("user-a");
        var firstCardId = deck.Cards[0].Id;
        var secondCardId = deck.Cards[1].Id;

        var missingApproval = deck.Confirm([firstCardId], [], Now);
        Assert.False(missingApproval.Succeeded);
        Assert.Equal("cards_require_approval", missingApproval.ErrorCode);
        Assert.Equal(PersonalDeckStatus.Draft, deck.Status);
        Assert.All(deck.Cards, card =>
        {
            Assert.True(card.IsIncluded);
            Assert.False(card.IsApproved);
        });

        var unknownCard = deck.Confirm([Guid.NewGuid()], [secondCardId], Now);
        Assert.False(unknownCard.Succeeded);
        Assert.Equal("unknown_card", unknownCard.ErrorCode);

        var duplicateSelection = deck.Confirm([firstCardId, firstCardId], [secondCardId], Now);
        Assert.False(duplicateSelection.Succeeded);
        Assert.Equal("invalid_card_selection", duplicateSelection.ErrorCode);

        var noIncludedCards = deck.Confirm([], [firstCardId, secondCardId], Now);
        Assert.False(noIncludedCards.Succeeded);
        Assert.Equal("no_included_cards", noIncludedCards.ErrorCode);

        var overlap = deck.Confirm([firstCardId], [firstCardId], Now);
        Assert.False(overlap.Succeeded);
        Assert.Equal("invalid_card_selection", overlap.ErrorCode);

        var confirmedAt = Now.AddMinutes(2);
        var confirmed = deck.Confirm([firstCardId, secondCardId], [], confirmedAt);
        Assert.True(confirmed.Succeeded);
        Assert.Equal(confirmedAt, deck.UpdatedAtUtc);

        var repeated = deck.Confirm([firstCardId, secondCardId], [], Now.AddMinutes(3));
        Assert.False(repeated.Succeeded);
        Assert.Equal("deck_not_draft", repeated.ErrorCode);
    }

    [Fact]
    public async Task UserDeckServiceDeletesDeckOnlyForItsOwner()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = CreateOptions(connection);
        Guid deckId;

        await using (var context = new UserDataContext(options))
        {
            await context.Database.MigrateAsync();
            var service = CreateService(context);
            deckId = (await ImportAsync(service, "user-a", ValidDocument)).Deck!.Id;
        }

        await using (var context = new UserDataContext(options))
        {
            var service = CreateService(context);
            Assert.False(await service.DeleteAsync("user-b", deckId, default));
            Assert.True(await service.DeleteAsync("user-a", deckId, default));
            Assert.Null(await service.GetAsync("user-a", deckId, default));
        }
    }

    private static DbContextOptions<UserDataContext> CreateOptions(SqliteConnection connection) =>
        new DbContextOptionsBuilder<UserDataContext>()
            .UseSqlite(connection)
            .Options;

    private static UserDeckService CreateService(UserDataContext context) =>
        new(
            new DeckJsonV1Parser(new FixedTimeProvider(Now)),
            new TabularDeckImportService(
                new TabularSourceReader(),
                new DeckJsonV1Parser(new FixedTimeProvider(Now))),
            new SqlPersonalDeckRepository(context),
            new FixedTimeProvider(Now));

    private static async Task<DeckImportResult> ImportAsync(
        UserDeckService service,
        string ownerId,
        string json)
    {
        using var document = JsonDocument.Parse(json);
        return await service.ImportAsync(document.RootElement, ownerId, default);
    }

    private static DeckImportResult Parse(string json, string ownerId)
    {
        using var document = JsonDocument.Parse(json);
        return new DeckJsonV1Parser(new FixedTimeProvider(Now)).Parse(document.RootElement, ownerId);
    }

    private static PersonalDeck CreateDraft(string ownerId)
    {
        var parser = new DeckJsonV1Parser(new FixedTimeProvider(Now));
        using var document = JsonDocument.Parse(ValidDocument);
        return parser.Parse(document.RootElement, ownerId).Deck
            ?? throw new Xunit.Sdk.XunitException("Valid fixture should produce a draft deck.");
    }

    private static string ValidDocument =>
        """
        {
          "format": "certif-buddy",
          "schemaVersion": 1,
          "title": "Cloud fundamentals",
          "cards": [
            {
              "type": "basic",
              "front": "What is an availability zone?",
              "back": "A physically separate location.",
              "choices": [],
              "correctChoiceIds": [],
              "explanation": null,
              "language": "en",
              "tags": ["cloud", "fundamentals"],
              "provenance": null
            },
            {
              "type": "mcq",
              "front": "Which is an availability zone?",
              "back": null,
              "choices": [
                {"id": "a", "text": "A region"},
                {"id": "b", "text": "A physically separate location"}
              ],
              "correctChoiceIds": ["b"],
              "explanation": "Zones are separate locations within a region.",
              "language": "fr",
              "tags": ["azure"],
              "provenance": {
                "sourceName": "Architecture notes",
                "locator": "page 4",
                "excerpt": "Availability zones are physically separate locations.",
                "answerOrigin": "source"
              }
            }
          ]
        }
        """;

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
