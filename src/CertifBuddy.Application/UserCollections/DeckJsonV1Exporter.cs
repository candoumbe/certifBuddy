using System.Text.Json;
using System.Text.Json.Serialization;
using CertifBuddy.Domain.UserCollections;

namespace CertifBuddy.Application.UserCollections;

public static class DeckJsonV1Exporter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public static string Export(PersonalDeck deck)
    {
        if (deck.Status != PersonalDeckStatus.Confirmed)
        {
            throw new InvalidOperationException("Only confirmed decks can be exported.");
        }

        var document = new
        {
            format = "certif-buddy",
            schemaVersion = 1,
            deck.Title,
            cards = deck.Cards
                .Where(card => card.IsIncluded)
                .Select(card => new
                {
                    card.Type,
                    card.Front,
                    card.Back,
                    choices = card.Choices.Select(choice => new { choice.Id, choice.Text }),
                    card.CorrectChoiceIds,
                    card.Explanation,
                    card.Language,
                    card.Tags,
                    card.Provenance
                })
        };

        return JsonSerializer.Serialize(document, SerializerOptions);
    }
}
