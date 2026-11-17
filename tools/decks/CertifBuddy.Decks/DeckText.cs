using System.Text;
using System.Text.RegularExpressions;
using CertifBuddy.Core;

namespace CertifBuddy.Decks;

public static class DeckText
{
    private static readonly Regex OrderedMarker = new(@"\G[0-9]+\. ", RegexOptions.CultureInvariant);

    public static string NormalizeInput(string text)
    {
        text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        return text.EndsWith('\n') ? text[..^1] : text;
    }

    public static string Escape(string text, bool keepLists = false, bool slots = true)
    {
        var output = new StringBuilder(text.Length + 16);
        var parts = SplitSlots(text, slots);
        var lineStart = true;
        for (var partIndex = 0; partIndex < parts.Count; partIndex++)
        {
            var (segment, isSlot) = parts[partIndex];
            if (isSlot)
            {
                output.Append("{{").Append(segment).Append("}}");
                lineStart = false;
                continue;
            }

            if (partIndex + 1 < parts.Count && segment.EndsWith('{'))
            {
                throw DeckDiagnostics.Invalid("TEXT_SLOT_BRACE_CONFLICT",
                    "Une accolade ouvrante précède directement un trou. Ajoutez une espace avant le marqueur ⟦id⟧.");
            }

            for (var index = 0; index < segment.Length; index++)
            {
                var atLineStart = index == 0 ? lineStart : segment[index - 1] == '\n';
                if (atLineStart && !keepLists)
                {
                    if (segment.AsSpan(index).StartsWith("- ", StringComparison.Ordinal))
                    {
                        output.Append('\\');
                    }
                    else if (OrderedMarker.Match(segment, index) is { Success: true } marker)
                    {
                        output.Append(segment, index, marker.Length - 2).Append("\\. ");
                        index += marker.Length - 1;
                        continue;
                    }
                }

                var character = segment[index];
                var pairedBrace = character is '{' or '}'
                    && (index > 0 && segment[index - 1] == character
                        || index + 1 < segment.Length && segment[index + 1] == character);
                if (character is '\\' or '*' or '`' || pairedBrace)
                {
                    output.Append('\\');
                }

                output.Append(character);
            }

            if (segment.Length > 0)
            {
                lineStart = segment[^1] == '\n';
            }
        }

        return output.ToString();
    }

    public static string Code(string text, int tabSize = 4, bool slots = true)
    {
        if (tabSize is < 0 or > 16)
        {
            throw new ArgumentOutOfRangeException(nameof(tabSize));
        }

        return string.Join('\n', text.Split('\n').Select(line =>
        {
            if (tabSize > 0 && line.Contains('\t'))
            {
                var expanded = new StringBuilder();
                foreach (var character in line)
                {
                    if (character == '\t')
                    {
                        expanded.Append(' ', tabSize - expanded.Length % tabSize);
                    }
                    else
                    {
                        expanded.Append(character);
                    }
                }

                line = expanded.ToString();
            }

            return string.Concat(SplitSlots(line, slots).Select(part =>
                part.IsSlot ? "{{" + part.Text + "}}" : InlineCode(part.Text)));
        }));
    }

    public static string Display(IEnumerable<DeckMarkdownToken> tokens) =>
        string.Concat(tokens.Select(token => token.Kind == DeckMarkdownKind.Reference
            ? $"⟦{token.Value.ToUpperInvariant()}⟧" : token.Value));

    private static string InlineCode(string content)
    {
        if (content.Length == 0)
        {
            return string.Empty;
        }

        var longest = 0;
        var run = 0;
        foreach (var character in content)
        {
            run = character == '`' ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }

        var delimiter = new string('`', longest + 1);
        return delimiter + (content[0] == '`' ? " " : "") + content
            + (content[^1] == '`' ? " " : "") + delimiter;
    }

    private static List<(string Text, bool IsSlot)> SplitSlots(string text, bool slots)
    {
        if (!slots)
        {
            return [(text, false)];
        }

        var parts = new List<(string, bool)>();
        var index = 0;
        while (index < text.Length)
        {
            var start = text.IndexOf('⟦', index);
            if (start < 0)
            {
                parts.Add((text[index..], false));
                break;
            }

            var close = text.IndexOf('⟧', start + 1);
            if (close < 0 || !DeckIdentifier.IsValid(text[(start + 1)..close]))
            {
                throw DeckDiagnostics.Invalid("MARKDOWN_REFERENCE_MALFORMED",
                    "Marqueur de trou incomplet ou identifiant invalide : utilisez ⟦id⟧.");
            }

            if (start > index)
            {
                parts.Add((text[index..start], false));
            }

            parts.Add((text[(start + 1)..close], true));
            index = close + 1;
        }

        return parts;
    }
}
