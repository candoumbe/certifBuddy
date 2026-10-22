using System.Text;

namespace CertifBuddy.Core;

public static class CardContentValidator
{
    public const int MaximumTagsPerCard = 20;
    private const int MaximumTagLength = 64;
    private const int MaximumLanguageLength = 255;

    public static CardContent ValidateAndNormalize(CardContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(content.Question);
        ArgumentNullException.ThrowIfNull(content.Answer);
        ArgumentNullException.ThrowIfNull(content.Tags);

        if (string.IsNullOrWhiteSpace(content.Question))
        {
            throw new ArgumentException("A question is required.", "question");
        }

        if (string.IsNullOrWhiteSpace(content.Answer))
        {
            throw new ArgumentException("An answer is required.", "answer");
        }

        string? language = content.Language;
        if (!string.IsNullOrWhiteSpace(language))
        {
            if (CountCharacters(language) is < 2 or > MaximumLanguageLength
                || !PackageImportParser.IsValidLanguageTag(language))
            {
                throw new ArgumentException("The language tag is invalid.", "language");
            }
        }

        if (content.Tags.Count > MaximumTagsPerCard)
        {
            throw new ArgumentException(
                $"A card can have at most {MaximumTagsPerCard} tags.",
                "tags");
        }

        var tags = new List<string>(content.Tags.Count);
        var uniqueTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in content.Tags)
        {
            ArgumentNullException.ThrowIfNull(value);
            var tag = value.Trim();
            if (CountCharacters(tag) is < 1 or > MaximumTagLength)
            {
                throw new ArgumentException(
                    $"A tag must contain between 1 and {MaximumTagLength} characters.",
                    "tags");
            }

            if (uniqueTags.Add(tag))
            {
                tags.Add(tag);
            }
        }

        return content with
        {
            Explanation = string.IsNullOrWhiteSpace(content.Explanation)
                ? null
                : content.Explanation,
            Language = string.IsNullOrWhiteSpace(language) ? null : language,
            Tags = tags
        };
    }

    private static int CountCharacters(string value) => value.EnumerateRunes().Count();
}
