using System.Text;
using System.Text.Json;
using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class DeckTextTests
{
    [TestMethod]
    public void Escape_ReferenceSelftestPreservesTwentyThousandFixedSeedLiteralStrings()
    {
        var known = new[]
        {
            "${{ parameters.env }}", "SELECT * FROM Logs WHERE Level = '*'", @"C:\Users\*\AppData",
            "Get-Item `\n  -Path C:\\", "- pas une puce\n2026. pas une liste", "a } b }} c {{ d { e",
            "{\"a\":{\"b\":1}}", "**gras** *italique* `code`", @"\{{ID}} et \\", "x\n\n- y\n10. z"
        };
        foreach (var source in known)
        {
            AssertLiteral(source);
        }

        const string alphabet = "ab 1.-*`\\{}\n_[]#>|~é";
        var random = new Random(1234);
        for (var iteration = 0; iteration < 20_000; iteration++)
        {
            var source = new StringBuilder();
            var length = random.Next(0, 25);
            for (var index = 0; index < length; index++)
            {
                source.Append(alphabet[random.Next(alphabet.Length)]);
            }
            AssertLiteral(source.ToString());
        }
    }

    [TestMethod]
    [DataRow("az group create -n rg-demo", "az group create -n rg-demo")]
    [DataRow("    -Name 'vm01' `x", "    -Name 'vm01' `x")]
    [DataRow("x = a * b", "x = a * b")]
    [DataRow("{{ not a ref }}", "{{ not a ref }}")]
    [DataRow("a `` b", "a `` b")]
    [DataRow("- item", "- item")]
    [DataRow("1. item", "1. item")]
    [DataRow(@"C:\Temp\*", @"C:\Temp\*")]
    [DataRow("`start", " `start")]
    [DataRow("end `", "end ` ")]
    [DataRow("`", " ` ")]
    [DataRow("`````", " ````` ")]
    [DataRow("   ", "   ")]
    public void Code_ReferenceCasesAndBacktickOnlyLinesRemainLiteral(string source, string expected)
    {
        var tokens = DeckMarkdown.Parse(DeckText.Code(source, tabSize: 0, slots: false));
        Assert.IsTrue(tokens.All(token => token.Kind == DeckMarkdownKind.Code));
        Assert.AreEqual(expected, DeckText.Display(tokens));
    }

    [TestMethod]
    public void Code_SlotsStayOutsideCodeAndTabsUseColumnStops()
    {
        var tokens = DeckMarkdown.Parse(DeckText.Code("az --sku ⟦sku⟧ --kind ⟦kind⟧"));
        CollectionAssert.AreEqual(new[] { DeckMarkdownKind.Code, DeckMarkdownKind.Reference,
            DeckMarkdownKind.Code, DeckMarkdownKind.Reference }, tokens.Select(token => token.Kind).ToArray());
        Assert.AreEqual("az --sku ⟦SKU⟧ --kind ⟦KIND⟧", DeckText.Display(tokens));
        Assert.AreEqual("param(\n    [string] $Name\n)",
            DeckText.Display(DeckMarkdown.Parse(DeckText.Code("param(\n\t[string] $Name\n)"))));
        Assert.AreEqual("ab  c   d", DeckText.Display(DeckMarkdown.Parse(DeckText.Code("ab\tc\td"))));
        Assert.AreEqual("\tvalue", DeckText.Display(DeckMarkdown.Parse(DeckText.Code("\tvalue", tabSize: 0))));
        Assert.AreEqual(new string(' ', 16) + "value",
            DeckText.Display(DeckMarkdown.Parse(DeckText.Code("\tvalue", tabSize: 16))));
    }

    [TestMethod]
    public void Escape_KeepListsPreservesOnlyListSyntaxAndSlots()
    {
        var tokens = DeckMarkdown.Parse(DeckText.Escape("- Affirmation 1 ⟦s1⟧\n- Affirmation *2* ⟦s2⟧", keepLists: true));
        CollectionAssert.AreEqual(new[] { DeckMarkdownKind.ListMarker, DeckMarkdownKind.Text, DeckMarkdownKind.Reference,
            DeckMarkdownKind.Text, DeckMarkdownKind.ListMarker, DeckMarkdownKind.Text, DeckMarkdownKind.Reference },
            tokens.Select(token => token.Kind).ToArray());
        Assert.IsTrue(tokens.All(token => !token.Bold && !token.Italic));
        Assert.AreEqual("• Affirmation 1 ⟦S1⟧\n• Affirmation *2* ⟦S2⟧", DeckText.Display(tokens));
        Assert.IsTrue(DeckMarkdown.Parse(DeckText.Escape("2026. choix", keepLists: true))
            .Any(token => token.Kind == DeckMarkdownKind.ListMarker));
    }

    [TestMethod]
    public void Slots_LiteralBracesDoNotSwallowFollowingReferences()
    {
        var tokens = DeckMarkdown.Parse(DeckText.Escape("Tapez {{ puis choisissez ⟦storage⟧ }}"));
        Assert.AreEqual("Tapez {{ puis choisissez ⟦STORAGE⟧ }}", DeckText.Display(tokens));
        Assert.HasCount(1, tokens.Where(token => token.Kind == DeckMarkdownKind.Reference).ToArray());
        var exception = Assert.ThrowsExactly<InvalidDataException>(() => DeckText.Escape("x {⟦a⟧"));
        Assert.AreEqual("TEXT_SLOT_BRACE_CONFLICT", DeckDiagnostics.Get(exception)!.Code);
        AssertLiteral("x {⟦a⟧");
        Assert.AreEqual("x {⟦A⟧", DeckText.Display(DeckMarkdown.Parse(DeckText.Code("x {⟦a⟧"))));
        Assert.AreEqual("⟦id⟧", DeckText.Display(DeckMarkdown.Parse(DeckText.Code("⟦id⟧", slots: false))));
    }

    [TestMethod]
    [DataRow("⟦")]
    [DataRow("⟦⟧")]
    [DataRow("⟦a b⟧")]
    [DataRow("⟦_id⟧")]
    [DataRow("⟦é⟧")]
    public void Slots_MalformedMarkersAreExplicitErrorsUnlessDisabled(string source)
    {
        var exception = Assert.ThrowsExactly<InvalidDataException>(() => DeckText.Escape(source));
        Assert.AreEqual("MARKDOWN_REFERENCE_MALFORMED", DeckDiagnostics.Get(exception)!.Code);
        AssertLiteral(source);
    }

    private static void AssertLiteral(string source)
    {
        var escaped = DeckText.Escape(source, slots: false);
        var tokens = DeckMarkdown.Parse(escaped);
        Assert.IsTrue(tokens.All(token => token.Kind == DeckMarkdownKind.Text && !token.Bold && !token.Italic),
            $"Unexpected formatting for {source}");
        Assert.AreEqual(source, DeckText.Display(tokens), $"Literal changed: {source}");

        var question = "Q\n" + source + "\nZ";
        var legacy = JsonSerializer.SerializeToUtf8Bytes(new
        {
            format = "certif-buddy", schemaVersion = 1, title = "Literal",
            cards = new[] { new { question, answer = "A" } }
        });
        var converted = LegacyDeckConverter.Convert(legacy).Cards.Single();
        var legacyTokens = DeckMarkdown.Parse(converted.Question);
        Assert.IsTrue(legacyTokens.All(token =>
            token.Kind == DeckMarkdownKind.Text && !token.Bold && !token.Italic));
        Assert.AreEqual(question, DeckText.Display(legacyTokens));
        Assert.AreEqual(DeckText.Escape(question, keepLists: false, slots: false), converted.Question);
    }
}
