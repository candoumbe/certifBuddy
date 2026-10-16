using System.Text.Json;
using CertifBuddy.Application.UserCollections;
using CertifBuddy.Domain.UserCollections;

namespace CertifBuddy.Api.Tests;

public sealed class DeckJsonV1ExporterTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DeckJsonV1ExporterIncludesOnlySelectedContentWithoutPersonalMetadata()
    {
        var includedCard = new DeckCard(
            Guid.NewGuid(),
            "mcq",
            "Which option is correct?",
            null,
            [new DeckChoice("yes", "Yes"), new DeckChoice("no", "No")],
            ["yes"],
            "The first choice is correct.",
            "en",
            ["review"],
            new DeckCardProvenance("notes.txt", "page 2", "A copied excerpt.", "source"),
            true,
            false);
        var excludedCard = new DeckCard(
            Guid.NewGuid(),
            "basic",
            "Excluded question",
            "Excluded answer",
            [],
            [],
            null,
            "fr",
            [],
            null,
            false,
            false);
        var deck = new PersonalDeck(
            Guid.NewGuid(),
            "private-owner-id",
            "Export test",
            PersonalDeckStatus.Draft,
            [includedCard, excludedCard],
            Now,
            Now);
        var confirmed = deck.Confirm([includedCard.Id], [excludedCard.Id], Now.AddMinutes(1));
        Assert.True(confirmed.Succeeded);

        var json = DeckJsonV1Exporter.Export(deck);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal("certif-buddy", root.GetProperty("format").GetString());
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("Export test", root.GetProperty("title").GetString());
        Assert.False(root.TryGetProperty("ownerId", out _));
        Assert.False(root.TryGetProperty("progress", out _));
        Assert.Single(root.GetProperty("cards").EnumerateArray());

        var card = root.GetProperty("cards")[0];
        Assert.Equal("mcq", card.GetProperty("type").GetString());
        Assert.Equal("Which option is correct?", card.GetProperty("front").GetString());
        Assert.Null(card.GetProperty("back").GetString());
        Assert.Equal("The first choice is correct.", card.GetProperty("explanation").GetString());
        Assert.Equal("en", card.GetProperty("language").GetString());
        Assert.Equal("review", card.GetProperty("tags")[0].GetString());
        Assert.Equal("yes", card.GetProperty("choices")[0].GetProperty("id").GetString());
        Assert.Equal("Yes", card.GetProperty("choices")[0].GetProperty("text").GetString());
        Assert.Equal("yes", card.GetProperty("correctChoiceIds")[0].GetString());
        Assert.Equal("notes.txt", card.GetProperty("provenance").GetProperty("sourceName").GetString());
        Assert.Equal("page 2", card.GetProperty("provenance").GetProperty("locator").GetString());
        Assert.Equal("A copied excerpt.", card.GetProperty("provenance").GetProperty("excerpt").GetString());
        Assert.Equal("source", card.GetProperty("provenance").GetProperty("answerOrigin").GetString());
        Assert.False(card.TryGetProperty("id", out _));
        Assert.False(card.TryGetProperty("isApproved", out _));
        Assert.False(card.TryGetProperty("isIncluded", out _));
        Assert.DoesNotContain("private-owner-id", json, StringComparison.Ordinal);
        Assert.DoesNotContain(includedCard.Id.ToString(), json, StringComparison.Ordinal);
    }

    [Fact]
    public void DeckJsonV1ExporterRejectsDraftDecks()
    {
        var deck = new PersonalDeck(
            Guid.NewGuid(),
            "user-a",
            "Draft",
            PersonalDeckStatus.Draft,
            [],
            Now,
            Now);

        Assert.Throws<InvalidOperationException>(() => DeckJsonV1Exporter.Export(deck));
    }
}
