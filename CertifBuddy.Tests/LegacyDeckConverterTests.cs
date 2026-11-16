using System.Text;
using System.Text.Json;
using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class LegacyDeckConverterTests
{
    [TestMethod]
    public void Convert_PreservesLiteralQuestionAnswerAndExplanationThroughCompiledRoundTrip()
    {
        const string question = "**bold** *italic* {{missing}} `code` `` ` ``\n- list\n1. item\n\\{{id}} C:\\temp";
        const string answer = @"\* {{broken `tick` **answer**";
        const string explanation = "``ticks`` {{unknown}}\n- explanation";
        var json = JsonSerializer.SerializeToUtf8Bytes(new
        {
            format = "certif-buddy",
            schemaVersion = 1,
            title = "Literal",
            cards = new[] { new { question, answer, explanation, language = "fr" } }
        });

        var converted = LegacyDeckConverter.Convert(json);
        var compiled = BdeckSerializer.Read(BdeckSerializer.Write(converted));
        var card = compiled.Cards.Single();

        Assert.AreEqual("fr", compiled.Language);
        AssertLiteral(question, card.Question);
        AssertLiteral(answer + "\n\n" + explanation, card.Answer);
    }

    [TestMethod]
    public void Convert_QcmPreservesEffectiveAnswerAndPlainOptionLabels()
    {
        var deck = LegacyDeckConverter.Convert(Encoding.UTF8.GetBytes("""
            {"format":"certif-buddy","schemaVersion":1,"title":"QCM","cards":[
              {"type":"QCM","question":"{{choice}} *literal*","explanation":"`why`",
               "choices":[{"text":"**first**","correct":true},{"text":"{{second}}","correct":false}]},
              {"type":"QCM","question":"Multiple",
               "choices":[{"text":"`one`","correct":true},{"text":"*two*","correct":true}]}
            ]}
            """));

        AssertLiteral("**first**\n\n`why`", deck.Cards[0].Answer);
        var radio = Assert.IsInstanceOfType<DeckChoiceControlV2>(deck.Cards[0].Elements.Single());
        CollectionAssert.AreEqual(new[] { "**first**", "{{second}}" }, radio.Options.Select(option => option.Label).ToArray());
        Assert.AreEqual("OPTION1", radio.Expected);
        AssertLiteral("`one`\n*two*", deck.Cards[1].Answer);
        CollectionAssert.AreEqual(new[] { "`one`", "*two*" },
            deck.Cards[1].Elements.Cast<DeckCheckboxV2>().Select(control => control.Label).ToArray());
    }

    [TestMethod]
    public void Convert_RequiresExplicitLanguageForMixedLegacyLanguages()
    {
        var json = Encoding.UTF8.GetBytes("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Mixed","cards":[
              {"question":"Q","answer":"A","language":"fr"},
              {"question":"Q","answer":"A"}
            ]}
            """);

        Assert.ThrowsExactly<InvalidDataException>(() => LegacyDeckConverter.Convert(json));
        Assert.AreEqual("en", LegacyDeckConverter.Convert(json, "en").Language);
    }

    private static void AssertLiteral(string expected, string? markdown)
    {
        var tokens = DeckMarkdown.Parse(markdown);
        Assert.AreEqual(expected, string.Concat(tokens.Select(token => token.Value)));
        Assert.IsTrue(tokens.All(token =>
            token.Kind == DeckMarkdownKind.Text && !token.Bold && !token.Italic));
    }
}
