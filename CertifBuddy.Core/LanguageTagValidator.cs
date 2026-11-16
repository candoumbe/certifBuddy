namespace CertifBuddy.Core;

public static class LanguageTagValidator
{
    private static readonly HashSet<string> Grandfathered = new(StringComparer.OrdinalIgnoreCase)
    {
        "art-lojban", "cel-gaulish", "en-GB-oed", "i-ami", "i-bnn", "i-default", "i-enochian",
        "i-hak", "i-klingon", "i-lux", "i-mingo", "i-navajo", "i-pwn", "i-tao", "i-tay",
        "i-tsu", "no-bok", "no-nyn", "sgn-BE-FR", "sgn-BE-NL", "sgn-CH-DE", "zh-guoyu",
        "zh-hakka", "zh-min", "zh-min-nan", "zh-xiang"
    };

    public static bool IsValid(string value)
    {
        if (Grandfathered.Contains(value))
        {
            return true;
        }

        var subtags = value.Split('-');
        if (string.Equals(subtags[0], "x", StringComparison.OrdinalIgnoreCase))
        {
            return subtags.Length > 1 && subtags.Skip(1).All(part => AlphaNumeric(part, 1, 8));
        }

        var index = 0;
        var language = subtags[index];
        if (Alpha(language, 2, 3))
        {
            index++;
            var extlangs = 0;
            while (index < subtags.Length && extlangs < 3 && Alpha(subtags[index], 3, 3))
            {
                extlangs++;
                index++;
            }
        }
        else if (Alpha(language, 4, 4) || Alpha(language, 5, 8))
        {
            index++;
        }
        else
        {
            return false;
        }

        if (index < subtags.Length && Alpha(subtags[index], 4, 4))
        {
            index++;
        }

        if (index < subtags.Length
            && (Alpha(subtags[index], 2, 2)
                || subtags[index].Length == 3 && subtags[index].All(char.IsAsciiDigit)))
        {
            index++;
        }

        while (index < subtags.Length
            && (AlphaNumeric(subtags[index], 5, 8)
                || subtags[index].Length == 4 && char.IsAsciiDigit(subtags[index][0])
                    && AlphaNumeric(subtags[index], 4, 4)))
        {
            index++;
        }

        var singletons = new HashSet<char>();
        while (index < subtags.Length && subtags[index].Length == 1
            && !string.Equals(subtags[index], "x", StringComparison.OrdinalIgnoreCase))
        {
            var singleton = char.ToLowerInvariant(subtags[index][0]);
            if (!char.IsAsciiLetterOrDigit(singleton) || !singletons.Add(singleton))
            {
                return false;
            }

            var first = ++index;
            while (index < subtags.Length && AlphaNumeric(subtags[index], 2, 8))
            {
                index++;
            }

            if (index == first)
            {
                return false;
            }
        }

        if (index < subtags.Length && string.Equals(subtags[index], "x", StringComparison.OrdinalIgnoreCase))
        {
            var first = ++index;
            while (index < subtags.Length && AlphaNumeric(subtags[index], 1, 8))
            {
                index++;
            }

            if (index == first)
            {
                return false;
            }
        }

        return index == subtags.Length;
    }

    private static bool Alpha(string value, int min, int max) =>
        value.Length >= min && value.Length <= max && value.All(char.IsAsciiLetter);

    private static bool AlphaNumeric(string value, int min, int max) =>
        value.Length >= min && value.Length <= max && value.All(char.IsAsciiLetterOrDigit);
}
