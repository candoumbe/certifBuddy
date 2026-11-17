using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class DeckMarkdownTests
{
    [TestMethod]
    public void Parse_EscapesMarkdownPunctuationAndCustomReferences()
    {
        const string source = """\*literal\* \*\*bold\*\* \`code\` \{{missing}} \\ \x""";
        var tokens = DeckMarkdown.Parse(source);

        Assert.AreEqual("""*literal* **bold** `code` {{missing}} \ \x""",
            string.Concat(tokens.Select(token => token.Value)));
        Assert.IsTrue(tokens.All(token => token.Kind == DeckMarkdownKind.Text && !token.Bold && !token.Italic));

        Assert.AreEqual(DeckMarkdownKind.ListMarker, DeckMarkdown.Parse("- item")[0].Kind);
        Assert.AreEqual(DeckMarkdownKind.Text, DeckMarkdown.Parse(@"\- item")[0].Kind);
        Assert.AreEqual("1. item", string.Concat(DeckMarkdown.Parse(@"1\. item").Select(token => token.Value)));
    }

    [TestMethod]
    public void Parse_CodeIsLiteralAndAllowsShorterBacktickSequences()
    {
        const string source = """**bold** *italic* ``a `tick` **plain** \* {{missing}} {{broken``""";
        var tokens = DeckMarkdown.Parse(source);
        var code = tokens.Single(token => token.Kind == DeckMarkdownKind.Code);

        Assert.AreEqual("""a `tick` **plain** \* {{missing}} {{broken""", code.Value);
        Assert.IsFalse(code.Bold);
        Assert.IsFalse(code.Italic);
        Assert.IsFalse(tokens.Any(token => token.Kind == DeckMarkdownKind.Reference));
        Assert.IsTrue(tokens.Any(token => token.Value == "bold" && token.Bold));
        Assert.IsTrue(tokens.Any(token => token.Value == "italic" && token.Italic));
    }

    [TestMethod]
    [DataRow("`**literal** {{unknown}}`", "**literal** {{unknown}}")]
    [DataRow("``a ` b``", "a ` b")]
    [DataRow("```a `` b ` c```", "a `` b ` c")]
    public void Parse_CodeUsesMatchingLongerDelimiters(string source, string expected)
    {
        var token = DeckMarkdown.Parse(source).Single();

        Assert.AreEqual(DeckMarkdownKind.Code, token.Kind);
        Assert.AreEqual(expected, token.Value);
    }

    [TestMethod]
    public void Parse_CodeCannotCrossLinesAndFencesRemainLiteral()
    {
        const string source = "`first\nsecond`\n```\n*italic*\n```";
        var tokens = DeckMarkdown.Parse(source);

        Assert.IsFalse(tokens.Any(token => token.Kind == DeckMarkdownKind.Code));
        Assert.IsTrue(tokens.Any(token => token.Value == "italic" && token.Italic));
        Assert.ThrowsExactly<InvalidDataException>(() => DeckMarkdown.Parse("`first\n{{missing"));
    }

    [TestMethod]
    public void Parse_EscapedBackslashDoesNotEscapeFollowingReference()
    {
        var tokens = DeckMarkdown.Parse(@"\\{{ID}}");

        Assert.AreEqual(@"\", tokens[0].Value);
        Assert.AreEqual(DeckMarkdownKind.Reference, tokens[1].Kind);
        Assert.AreEqual("ID", tokens[1].Value);
    }

    [TestMethod]
    public void Escape_PreservesAllPunctuationAndLineBreaks()
    {
        const string text = """
            **bold** *italic* {{id}} {{broken }} `code` `` ` ``
            - item
            1. item
            C:\folder\*file* \{{id}} [link](https://example.test) <tag>
            """;
        var tokens = DeckMarkdown.Parse(DeckText.Escape(text, keepLists: false, slots: false));

        Assert.AreEqual(text, string.Concat(tokens.Select(token => token.Value)));
        Assert.IsTrue(tokens.All(token => token.Kind == DeckMarkdownKind.Text && !token.Bold && !token.Italic));
    }
}
