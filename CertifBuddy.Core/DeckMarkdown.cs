using System.Text;

namespace CertifBuddy.Core;

public enum DeckMarkdownKind
{
    Text,
    Code,
    Reference,
    ListMarker
}

public sealed record DeckMarkdownToken(
    DeckMarkdownKind Kind,
    string Value,
    int Start,
    int Length,
    bool Bold = false,
    bool Italic = false);

public static class DeckMarkdown
{
    private const string Escapable = "!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";

    public static IReadOnlyList<DeckMarkdownToken> Parse(string? text)
    {
        var tokens = new List<DeckMarkdownToken>();
        if (text is not null)
        {
            ParseRange(text, 0, text.Length, tokens, false, false, 0);
        }

        return tokens;
    }

    public static bool HasVisibleText(string? text) =>
        Parse(text).Any(token =>
            token.Kind is DeckMarkdownKind.Text or DeckMarkdownKind.Code
            && !string.IsNullOrWhiteSpace(token.Value));

    public static string EscapeLiteral(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var result = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            if (Escapable.Contains(character))
            {
                result.Append('\\');
            }

            result.Append(character);
        }

        return result.ToString();
    }

    private static void ParseRange(
        string text,
        int start,
        int end,
        List<DeckMarkdownToken> tokens,
        bool bold,
        bool italic,
        int depth)
    {
        for (var index = start; index < end;)
        {
            var tokenStart = index;
            var kind = DeckMarkdownKind.Text;
            string value;
            if (text[index] == '\\' && index + 1 < end && Escapable.Contains(text[index + 1]))
            {
                if (index + 2 < end && text[index + 1] == '{' && text[index + 2] == '{')
                {
                    var close = text.IndexOf("}}", index + 3, end - index - 3, StringComparison.Ordinal);
                    if (close >= 0)
                    {
                        index = close + 2;
                        value = text[(tokenStart + 1)..index];
                    }
                    else
                    {
                        // An escaped opener cannot introduce a reference.
                        index += 3;
                        value = "{{";
                    }
                }
                else
                {
                    value = text[index + 1].ToString();
                    index += 2;
                }
            }
            else if (text[index] == '`')
            {
                if (TryReadCode(text, index, end, out var codeEnd, out value))
                {
                    kind = DeckMarkdownKind.Code;
                    index = codeEnd;
                }
                else
                {
                    while (index < end && text[index] == '`')
                    {
                        index++;
                    }

                    value = text[tokenStart..index];
                }
            }
            else if (index + 1 < end && text[index] == '{' && text[index + 1] == '{')
            {
                var close = text.IndexOf("}}", index + 2, end - index - 2, StringComparison.Ordinal);
                if (close < 0 || text.AsSpan(index, close - index).ContainsAny('\r', '\n'))
                {
                    throw DeckDiagnostics.Invalid("MARKDOWN_REFERENCE_MALFORMED", "référence d’élément mal formée");
                }

                kind = DeckMarkdownKind.Reference;
                value = text[(index + 2)..close];
                index = close + 2;
            }
            else if (index + 1 < end && text[index] == '}' && text[index + 1] == '}')
            {
                throw DeckDiagnostics.Invalid("MARKDOWN_REFERENCE_MALFORMED", "référence d’élément mal formée");
            }
            else if (text[index] == '*' && depth < 32
                && TryReadEmphasis(text, index, end, out var markerLength, out var emphasisEnd))
            {
                ParseRange(text, index + markerLength, emphasisEnd, tokens,
                    bold || markerLength == 2, italic || markerLength == 1, depth + 1);
                index = emphasisEnd + markerLength;
                continue;
            }
            else if ((index == 0 || text[index - 1] is '\r' or '\n')
                && TryReadListMarker(text, index, end, out var markerEnd, out value))
            {
                kind = DeckMarkdownKind.ListMarker;
                index = markerEnd;
            }
            else
            {
                value = text[index++].ToString();
            }

            if (tokens.Count > 0 && kind == DeckMarkdownKind.Text
                && tokens[^1] is { Kind: DeckMarkdownKind.Text } previous
                && previous.Start + previous.Length == tokenStart
                && previous.Bold == bold && previous.Italic == italic)
            {
                // Keep text runs bounded without repeatedly copying a growing string.
                if (previous.Length < 256)
                {
                    tokens[^1] = previous with
                    {
                        Value = previous.Value + value,
                        Length = index - previous.Start
                    };
                    continue;
                }
            }

            tokens.Add(new DeckMarkdownToken(kind, value, tokenStart, index - tokenStart, bold, italic));
        }
    }

    private static bool TryReadCode(string text, int start, int end, out int codeEnd, out string value)
    {
        var delimiterEnd = start;
        while (delimiterEnd < end && text[delimiterEnd] == '`')
        {
            delimiterEnd++;
        }

        var length = delimiterEnd - start;
        for (var index = delimiterEnd; index < end && text[index] is not ('\r' or '\n'); index++)
        {
            if (text[index] != '`')
            {
                continue;
            }

            var runEnd = index;
            while (runEnd < end && text[runEnd] == '`')
            {
                runEnd++;
            }

            if (runEnd - index == length)
            {
                value = text[delimiterEnd..index];
                codeEnd = runEnd;
                return true;
            }

            if (runEnd - index > length)
            {
                break;
            }

            index = runEnd - 1;
        }

        codeEnd = start;
        value = string.Empty;
        return false;
    }

    private static bool TryReadEmphasis(
        string text, int start, int end, out int length, out int close)
    {
        length = start + 1 < end && text[start + 1] == '*' ? 2 : 1;
        for (var index = start + length; index < end; index++)
        {
            if (text[index] == '\\' && index + 1 < end && Escapable.Contains(text[index + 1]))
            {
                index++;
            }
            else if (text[index] == '`' && TryReadCode(text, index, end, out var codeEnd, out _))
            {
                index = codeEnd - 1;
            }
            else if (text[index] == '*' && index > start + length
                && (length == 1 || index + 1 < end && text[index + 1] == '*'))
            {
                close = index;
                return true;
            }
        }

        close = end;
        return false;
    }

    private static bool TryReadListMarker(
        string text, int start, int end, out int markerEnd, out string value)
    {
        markerEnd = start;
        value = string.Empty;
        if (text[start] == '-' && start + 1 < end && text[start + 1] == ' ')
        {
            markerEnd = start + 2;
            value = "• ";
            return true;
        }

        var index = start;
        while (index < end && text[index] is >= '0' and <= '9')
        {
            index++;
        }

        if (index > start && index + 1 < end && text[index] == '.' && text[index + 1] == ' ')
        {
            markerEnd = index + 2;
            value = text[start..markerEnd];
            return true;
        }

        return false;
    }
}
