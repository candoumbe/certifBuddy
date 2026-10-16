using System.Text.Json;
using CertifBuddy.Application.UserCollections;

namespace CertifBuddy.Api.Tests;

public sealed class DeckJsonV1ParserTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);

    private readonly DeckJsonV1Parser _parser = new(new FixedTimeProvider(Now));

    [Fact]
    public void DeckJsonV1ParserAcceptsBasicAndMcqAndCreatesUnapprovedServerOwnedCards()
    {
        var result = Parse(ValidDocument, "user-a");

        Assert.True(result.IsValid);
        Assert.NotNull(result.Deck);
        Assert.Equal("Cloud fundamentals", result.Deck.Title);
        Assert.Equal("user-a", result.Deck.OwnerId);
        Assert.Equal("draft", result.Deck.Status.ToString().ToLowerInvariant());
        Assert.Equal(Now, result.Deck.CreatedAtUtc);
        Assert.Equal(2, result.Deck.Cards.Count);
        Assert.All(result.Deck.Cards, card =>
        {
            Assert.NotEqual(Guid.Empty, card.Id);
            Assert.True(card.IsIncluded);
            Assert.False(card.IsApproved);
        });
        Assert.NotEqual(result.Deck.Cards[0].Id, result.Deck.Cards[1].Id);
        Assert.Equal("basic", result.Deck.Cards[0].Type);
        Assert.Equal("What is an availability zone?", result.Deck.Cards[0].Front);
        Assert.Equal("A physically separate location.", result.Deck.Cards[0].Back);
        Assert.Equal("en", result.Deck.Cards[0].Language);
        Assert.Equal(["cloud", "fundamentals"], result.Deck.Cards[0].Tags);
        Assert.Equal("mcq", result.Deck.Cards[1].Type);
        Assert.Equal(["b"], result.Deck.Cards[1].CorrectChoiceIds);
        Assert.Equal("source", result.Deck.Cards[1].Provenance?.AnswerOrigin);
    }

    [Theory]
    [MemberData(nameof(InvalidDocuments))]
    public void DeckJsonV1ParserRejectsInvalidContracts(InvalidDeck testCase)
    {
        var result = Parse(testCase.Json, "user-a");

        Assert.False(result.IsValid);
        Assert.Null(result.Deck);
        Assert.Contains(result.Errors, error => error.Code == testCase.ExpectedCode);
    }

    [Fact]
    public void DeckJsonV1ParserAcceptsMinimumAndMaximumCardCounts()
    {
        var oneCard = CreateDocument([BasicCard]);
        var twoThousandCards = CreateDocument(Enumerable.Repeat(BasicCard, 2_000));

        Assert.True(Parse(oneCard, "user-a").IsValid);
        var maximumResult = Parse(twoThousandCards, "user-a");
        Assert.True(maximumResult.IsValid);
        Assert.Equal(2_000, maximumResult.Deck!.Cards.Count);
    }

    [Fact]
    public void DeckJsonV1ParserEnforcesTheDocumentedTitleBoundary()
    {
        var titleAtLimit = CreateDocument([BasicCard])
            .Replace("\"Test deck\"", JsonSerializer.Serialize(new string('t', 200)), StringComparison.Ordinal);
        var titleOverLimit = CreateDocument([BasicCard])
            .Replace("\"Test deck\"", JsonSerializer.Serialize(new string('t', 201)), StringComparison.Ordinal);

        Assert.True(Parse(titleAtLimit, "user-a").IsValid);
        var invalidResult = Parse(titleOverLimit, "user-a");
        Assert.False(invalidResult.IsValid);
        Assert.Contains(invalidResult.Errors, error => error.Code == "value_too_long");
    }

    public static TheoryData<InvalidDeck> InvalidDocuments =>
    [
        new("unsupported format", ValidDocument.Replace("\"certif-buddy\"", "\"other\"", StringComparison.Ordinal), "unsupported_format"),
        new("unsupported schema version", ValidDocument.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal), "unsupported_schema_version"),
        new("non-object root", "[]", "invalid_type"),
        new("unknown root property", ValidDocument.Replace("\"title\":", "\"unexpected\": true, \"title\":", StringComparison.Ordinal), "unknown_property"),
        new("duplicate root property", ValidDocument.Replace("\"title\": \"Cloud fundamentals\",", "\"title\": \"Cloud fundamentals\", \"title\": \"Duplicate\",", StringComparison.Ordinal), "duplicate_property"),
        new("unknown card property", ValidDocument.Replace("\"type\": \"basic\"", "\"unknown\": true, \"type\": \"basic\"", StringComparison.Ordinal), "unknown_property"),
        new("unsupported card type", ValidDocument.Replace("\"type\": \"basic\"", "\"type\": \"essay\"", StringComparison.Ordinal), "unsupported_card_type"),
        new("missing title", ValidDocument.Replace("\"title\": \"Cloud fundamentals\",", string.Empty, StringComparison.Ordinal), "required_property"),
        new("empty front", ValidDocument.Replace("\"front\": \"What is an availability zone?\"", "\"front\": \" \"", StringComparison.Ordinal), "required_value"),
        new("basic card without answer", ValidDocument.Replace("\"back\": \"A physically separate location.\"", "\"back\": null", StringComparison.Ordinal), "required_value"),
        new("basic card with choices", ValidDocument.Replace("\"choices\": []", "\"choices\": [{\"id\":\"a\",\"text\":\"Answer\"}]", StringComparison.Ordinal), "invalid_basic_card"),
        new("MCQ with fewer than two choices", CreateDocument([McqCardWithOneChoice]), "too_few_choices"),
        new("MCQ back must be null", ValidDocument.Replace("\"back\": null", "\"back\": \"Answer\"", StringComparison.Ordinal), "invalid_mcq_back"),
        new("MCQ with unknown correct choice", ValidDocument.Replace("\"correctChoiceIds\": [\"b\"]", "\"correctChoiceIds\": [\"missing\"]", StringComparison.Ordinal), "invalid_correct_choice"),
        new("duplicate correct choice IDs", ValidDocument.Replace("\"correctChoiceIds\": [\"b\"]", "\"correctChoiceIds\": [\"b\", \"b\"]", StringComparison.Ordinal), "duplicate_correct_choice"),
        new("empty choice ID", ValidDocument.Replace("\"id\": \"a\", \"text\": \"A region\"", "\"id\": \" \", \"text\": \"A region\"", StringComparison.Ordinal), "required_value"),
        new("duplicate choice IDs", ValidDocument.Replace("{\"id\": \"b\", \"text\": \"A physically separate location\"}", "{\"id\": \"a\", \"text\": \"A physically separate location\"}", StringComparison.Ordinal), "duplicate_choice_id"),
        new("unsupported card language", ValidDocument.Replace("\"language\": \"en\"", "\"language\": \"de\"", StringComparison.Ordinal), "invalid_language"),
        new("invalid tag item", ValidDocument.Replace("\"tags\": [\"cloud\", \"fundamentals\"]", "\"tags\": [null]", StringComparison.Ordinal), "invalid_type"),
        new("invalid provenance origin", ValidDocument.Replace("\"answerOrigin\": \"source\"", "\"answerOrigin\": \"guessed\"", StringComparison.Ordinal), "invalid_answer_origin"),
        new("unknown provenance property", ValidDocument.Replace("\"answerOrigin\": \"source\"", "\"answerOrigin\": \"source\", \"userId\": \"other-user\"", StringComparison.Ordinal), "unknown_property"),
        new("missing provenance origin", CreateDocument([McqCardWithMissingAnswerOrigin]), "required_property"),
        new("missing required tags", ValidDocument.Replace("\"tags\": [\"cloud\", \"fundamentals\"],", string.Empty, StringComparison.Ordinal), "required_property"),
        new("missing required provenance", ValidDocument.Replace("\"provenance\": null", "\"unused\": null", StringComparison.Ordinal), "required_property"),
        new("empty card collection", CreateDocument([]), "invalid_card_count"),
        new("too many cards", CreateDocument(Enumerable.Repeat(BasicCard, 2_001)), "invalid_card_count")
    ];

    private DeckImportResult Parse(string json, string ownerId)
    {
        using var document = JsonDocument.Parse(json);
        return _parser.Parse(document.RootElement, ownerId);
    }

    private static string CreateDocument(IEnumerable<string> cards) =>
        $$"""
        {
          "format": "certif-buddy",
          "schemaVersion": 1,
          "title": "Test deck",
          "cards": [{{string.Join(",", cards)}}]
        }
        """;

    private static string ValidDocument =>
        $$"""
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

    private const string BasicCard =
        """
        {
          "type": "basic",
          "front": "Question",
          "back": "Answer",
          "choices": [],
          "correctChoiceIds": [],
          "explanation": null,
          "language": "en",
          "tags": [],
          "provenance": null
        }
        """;

    private const string McqCardWithOneChoice =
        """
        {
          "type": "mcq",
          "front": "Question",
          "back": null,
          "choices": [{"id": "a", "text": "Answer"}],
          "correctChoiceIds": ["a"],
          "explanation": null,
          "language": "en",
          "tags": [],
          "provenance": null
        }
        """;

    private const string McqCardWithMissingAnswerOrigin =
        """
        {
          "type": "mcq",
          "front": "Question",
          "back": null,
          "choices": [{"id": "a", "text": "Answer"}, {"id": "b", "text": "Other"}],
          "correctChoiceIds": ["a"],
          "explanation": null,
          "language": "en",
          "tags": [],
          "provenance": {
            "sourceName": null,
            "locator": null,
            "excerpt": null
          }
        }
        """;

    public sealed record InvalidDeck(string Name, string Json, string ExpectedCode)
    {
        public override string ToString() => Name;
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
