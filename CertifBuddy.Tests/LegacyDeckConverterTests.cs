using System.Text;
using System.Text.Json;
using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class LegacyDeckConverterTests
{
    [TestMethod]
    [DataRow("*", @"\*")]
    [DataRow("**x**", @"\*\*x\*\*")]
    [DataRow("`x`", @"\`x\`")]
    [DataRow("{{id}}", @"\{\{id\}\}")]
    [DataRow("}}", @"\}\}")]
    [DataRow("- item\n1. item", "\\- item\n1\\. item")]
    [DataRow(@"C:\Users\*", @"C:\\Users\\\*")]
    [DataRow("[lien](url) # > _ , . ? ! { } ⟦x⟧", "[lien](url) # > _ , . ? ! { } ⟦x⟧")]
    public void Convert_UsesOnlyMinimalEscapingAndDecompilesReadably(string source, string escaped)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(new
        {
            format = "certif-buddy", schemaVersion = 1, title = "Literal",
            cards = new[] { new { question = source, answer = source } }
        });
        var deck = LegacyDeckConverter.Convert(json);
        Assert.AreEqual(escaped, deck.Cards[0].Question);
        Assert.AreEqual(escaped, deck.Cards[0].Answer);
        AssertLiteral(source, deck.Cards[0].Question);
        AssertLiteral(source, deck.Cards[0].Answer);

        var compiled = BdeckSerializer.Read(BdeckSerializer.Write(deck));
        var decompiled = new DeckV2Parser().Parse(DeckYamlSerializer.Write(compiled), Path.GetTempPath());
        Assert.AreEqual(deck.Uid, decompiled.Uid);
        Assert.AreEqual(deck.Cards[0].Uid, decompiled.Cards[0].Uid);
        Assert.AreEqual(escaped, decompiled.Cards[0].Question);
        AssertLiteral(source, decompiled.Cards[0].Question);
    }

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
    public void Convert_PreservesImageSectionsBytesAndTagsWithoutReusingGeneratedIdentities()
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(new
        {
            format = "certif-buddy",
            schemaVersion = 1,
            title = "Images",
            cards = new[]
            {
                new { question = "Q", answer = "A", image = CardImageTestData.Png,
                    answerImage = CardImageTestData.Png, tags = new[] { "one", "two" } }
            }
        });
        var first = LegacyDeckConverter.Convert(json);
        var second = LegacyDeckConverter.Convert(json);
        var compiled = BdeckSerializer.Read(BdeckSerializer.Write(first));

        Assert.AreNotEqual(first.Uid, second.Uid);
        Assert.AreNotEqual(first.Cards[0].Uid, second.Cards[0].Uid);
        Assert.IsNull(first.Language);
        CollectionAssert.AreEqual(new[] { "one", "two" }, compiled.Cards[0].Tags.ToArray());
        var images = compiled.Cards[0].Elements.Cast<DeckImageV2>().ToArray();
        Assert.AreEqual(DeckSection.Question, images[0].Section);
        Assert.AreEqual(DeckSection.Answer, images[1].Section);
        foreach (var image in images)
        {
            CollectionAssert.AreEqual(CardImageTestData.Png, image.ImageData);
        }
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("en")]
    public void Convert_RequiresExplicitLanguageForMixedLegacyLanguages(string? secondLanguage)
    {
        var cards = new[]
        {
            new Dictionary<string, object> { ["question"] = "Q", ["answer"] = "A", ["language"] = "fr" },
            new Dictionary<string, object> { ["question"] = "Q", ["answer"] = "A" }
        };
        if (secondLanguage is not null)
        {
            cards[1]["language"] = secondLanguage;
        }

        var json = JsonSerializer.SerializeToUtf8Bytes(new
        {
            format = "certif-buddy", schemaVersion = 1, title = "Mixed", cards
        });

        Assert.ThrowsExactly<InvalidDataException>(() => LegacyDeckConverter.Convert(json));
        Assert.AreEqual("en", LegacyDeckConverter.Convert(json, "en").Language);
    }

    [TestMethod]
    public void Convert_PreservesAHomogeneousLanguageAcrossMultipleCards()
    {
        var deck = LegacyDeckConverter.Convert(Encoding.UTF8.GetBytes("""
            {"format":"certif-buddy","schemaVersion":1,"title":"French","cards":[
              {"question":"Q1","answer":"A1","language":"fr"},
              {"question":"Q2","answer":"A2","language":"fr"}
            ]}
            """));

        Assert.AreEqual("fr", deck.Language);
    }

    private static void AssertLiteral(string expected, string? markdown)
    {
        var tokens = DeckMarkdown.Parse(markdown);
        Assert.AreEqual(expected, string.Concat(tokens.Select(token => token.Value)));
        Assert.IsTrue(tokens.All(token =>
            token.Kind == DeckMarkdownKind.Text && !token.Bold && !token.Italic));
    }
}
