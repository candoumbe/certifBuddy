using CertifBuddy.Core;

namespace CertifBuddy.Decks;

public static class LegacyDeckConverter
{
    /// <summary>
    /// Converts v1 JSON to a validated deck with new identities, without importing local review history.
    /// Text is escaped for literal display; control labels remain plain text.
    /// </summary>
    /// <param name="jsonUtf8">The original Certif Buddy v1 JSON document.</param>
    /// <param name="language">An explicit deck language, required when source languages differ.</param>
    public static DeckV2 Convert(ReadOnlySpan<byte> jsonUtf8, string? language = null, bool validateBusiness = true)
    {
        var source = new PackageImportParser().Parse(jsonUtf8);
        var languages = source.Cards.Select(card => card.Language)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (language is null && languages.Length > 1)
        {
            throw DeckDiagnostics.Invalid("LEGACY_LANGUAGE_REQUIRED",
                "Une langue explicite est requise pour convertir ce deck legacy.", "$.language");
        }

        var deck = new DeckV2(
            Guid.NewGuid().ToString("D").ToUpperInvariant(),
            source.Title,
            language ?? languages.SingleOrDefault(),
            source.Cards.Select(card => DeckContentFactory.FromPlainCard(card, Guid.NewGuid().ToString("D"))).ToArray());
        DeckV2Validator.Validate(deck, validateBusiness);
        return deck;
    }
}
