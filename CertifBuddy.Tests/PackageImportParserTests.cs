using System.Text;
using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class PackageImportParserTests
{
    private readonly PackageImportParser _parser = new();

    [TestMethod]
    public void Parse_ValidPackage_PreservesContentOrderAndDuplicateCards()
    {
        const string question = "  Que signifie « DNS » ?\n";
        const string answer = "<script>alert('inactif')</script> & IPv6";
        const string explanation = "Café, \"réseau\" et Unicode : é";
        var json = """
            {
              "format": "certif-buddy",
              "schemaVersion": 1,
              "title": "  Réseaux  ",
              "cards": [
                {
                  "question": "  Que signifie « DNS » ?\n",
                  "answer": "<script>alert('inactif')</script> & IPv6",
                  "explanation": "Café, \"réseau\" et Unicode : é",
                  "language": "fr-CA",
                  "tags": [" réseau ", "RÉSEAU", "DNS"]
                },
                {
                  "question": "  Que signifie « DNS » ?\n",
                  "answer": "<script>alert('inactif')</script> & IPv6",
                  "explanation": "Café, \"réseau\" et Unicode : é",
                  "language": "fr-CA",
                  "tags": ["réseau", "DNS"]
                }
              ]
            }
            """;

        var package = Parse(json);

        Assert.AreEqual("Réseaux", package.Title);
        Assert.HasCount(2, package.Cards);
        Assert.AreEqual(question, package.Cards[0].Question);
        Assert.AreEqual(answer, package.Cards[0].Answer);
        Assert.AreEqual(explanation, package.Cards[0].Explanation);
        Assert.AreEqual("fr-CA", package.Cards[0].Language);
        CollectionAssert.AreEqual(new[] { "réseau", "DNS" }, package.Cards[0].Tags.ToArray());
        Assert.AreEqual(package.Cards[0].Question, package.Cards[1].Question);
        Assert.AreEqual(package.Cards[0].Answer, package.Cards[1].Answer);
        Assert.AreNotSame(package.Cards[0], package.Cards[1]);
    }

    [TestMethod]
    public void Parse_MinimalCard_UsesOptionalFieldDefaults()
    {
        var package = Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Minimal","cards":[
              {"question":"Q","answer":"A"}
            ]}
            """);

        Assert.IsNull(package.Cards[0].Explanation);
        Assert.IsNull(package.Cards[0].Language);
        Assert.IsEmpty(package.Cards[0].Tags);
    }

    [TestMethod]
    public void Parse_ImageOnlyQuestion_AcceptsBase64Png()
    {
        var image = CardImageTestData.Png;
        var json = $$"""
            {"format":"certif-buddy","schemaVersion":1,"title":"Illustrée","cards":[
              {"image":"{{Convert.ToBase64String(image)}}","answer":"Réponse"}
            ]}
            """;

        var card = Parse(json).Cards[0];

        Assert.AreEqual(string.Empty, card.Question);
        CollectionAssert.AreEqual(image, card.ImageData);
        Assert.AreEqual("Réponse", card.Answer);
    }

    [TestMethod]
    public void Parse_AnswerImage_AcceptsBase64Png()
    {
        var image = CardImageTestData.Png;
        var json = $$"""
            {"format":"certif-buddy","schemaVersion":1,"title":"Illustrée","cards":[
              {"question":"Question","answer":"Réponse","answerImage":"{{Convert.ToBase64String(image)}}"}
            ]}
            """;

        var card = Parse(json).Cards[0];

        CollectionAssert.AreEqual(image, card.AnswerImageData);
    }

    [TestMethod]
    public void Parse_InvalidAnswerImage_ReportsItsJsonPath()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Illustrée","cards":[
              {"question":"Question","answer":"Réponse","answerImage":"bm90IGFuIGltYWdl"}
            ]}
            """));

        StringAssert.Contains(exception.Message, "$.cards[0].answerImage");
    }

    [TestMethod]
    public void Parse_InvalidQuestionImage_ReportsItsJsonPath()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Illustrée","cards":[
              {"question":"","image":"bm90IGFuIGltYWdl","answer":"Réponse"}
            ]}
            """));

        StringAssert.Contains(exception.Message, "$.cards[0].image");
    }

    [TestMethod]
    public void Parse_NullQuestionWithImage_RejectsWrongQuestionType()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse($$"""
            {"format":"certif-buddy","schemaVersion":1,"title":"Illustrée","cards":[
              {"question":null,"image":"{{Convert.ToBase64String(CardImageTestData.Png)}}","answer":"Réponse"}
            ]}
            """));

        StringAssert.Contains(exception.Message, "$.cards[0].question");
    }

    [TestMethod]
    public void PackageImportTemplate_IsValidV1AndContainsEditableExamples()
    {
        var package = _parser.Parse(Encoding.UTF8.GetBytes(PackageImportTemplate.CreateJson()));

        Assert.AreEqual("Mon paquet de révision", package.Title);
        Assert.HasCount(3, package.Cards);
        Assert.AreEqual(CardType.Card, package.Cards[0].Type);
        Assert.AreEqual("Remplacez cette question", package.Cards[0].Question);
        Assert.AreEqual("Remplacez cette réponse", package.Cards[0].Answer);
        Assert.AreEqual("Explication facultative", package.Cards[0].Explanation);
        Assert.AreEqual("fr", package.Cards[0].Language);
        CollectionAssert.AreEqual(new[] { "exemple" }, package.Cards[0].Tags.ToArray());
        Assert.IsEmpty(package.Cards[0].Choices);
    }

    [TestMethod]
    public void PackageImportTemplate_ShowsSingleAndMultipleAnswerQcm()
    {
        var package = _parser.Parse(Encoding.UTF8.GetBytes(PackageImportTemplate.CreateJson()));
        var single = package.Cards[1];
        var multiple = package.Cards[2];

        Assert.AreEqual(CardType.Qcm, single.Type);
        Assert.IsFalse(CardChoices.HasMultipleCorrectAnswers(single.Choices));
        Assert.AreEqual(CardChoices.DeriveAnswer(single.Choices), single.Answer);
        Assert.AreEqual(CardType.Qcm, multiple.Type);
        Assert.IsTrue(CardChoices.HasMultipleCorrectAnswers(multiple.Choices));
        Assert.IsTrue(CardChoices.HasCustomAnswer(multiple.Type, multiple.Answer, multiple.Choices));
    }

    [TestMethod]
    public void Parse_NullExplanation_IsTreatedAsAbsent()
    {
        var package = Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Minimal","cards":[
              {"question":"Q","answer":"A","explanation":null}
            ]}
            """);

        Assert.IsNull(package.Cards[0].Explanation);
    }

    [TestMethod]
    public void Parse_Utf8Bom_AcceptsValidPackage()
    {
        var json = Encoding.UTF8.GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(ValidMinimalJson))
            .ToArray();

        var package = _parser.Parse(json);

        Assert.AreEqual("Minimal", package.Title);
    }

    [TestMethod]
    public void Parse_ValidLanguageTags_AcceptsScriptRegionExtensionAndPrivateUse()
    {
        var package = Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Langues","cards":[
              {"question":"Q1","answer":"A1","language":"zh-Hant-TW"},
              {"question":"Q2","answer":"A2","language":"en-US-u-ca-gregory"},
              {"question":"Q3","answer":"A3","language":"x-private"}
            ]}
            """);

        CollectionAssert.AreEqual(
            new string?[] { "zh-Hant-TW", "en-US-u-ca-gregory", "x-private" },
            package.Cards.Select(card => card.Language).ToArray());
    }

    [TestMethod]
    public void Parse_InvalidLanguageTag_ReportsCardFieldPath()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Langue","cards":[
              {"question":"Q","answer":"A","language":"en--US"}
            ]}
            """));

        StringAssert.Contains(exception.Message, "$.cards[0].language");
    }

    [TestMethod]
    public void Parse_DuplicateLanguageExtensionSingleton_RejectsTag()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Langue","cards":[
              {"question":"Q","answer":"A","language":"en-u-ca-u-nu"}
            ]}
            """));

        StringAssert.Contains(exception.Message, "$.cards[0].language");
    }

    [TestMethod]
    public void Parse_UnknownRootProperty_ReportsPropertyPath()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Minimal","cards":[
              {"question":"Q","answer":"A"}
            ],"extra":true}
            """));

        StringAssert.Contains(exception.Message, "$.extra");
        StringAssert.Contains(exception.Message, "inconnue");
    }

    [TestMethod]
    public void Parse_UnknownCardProperty_ReportsCardPropertyPath()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Minimal","cards":[
              {"question":"Q","answer":"A","progress":3}
            ]}
            """));

        StringAssert.Contains(exception.Message, "$.cards[0].progress");
    }

    [TestMethod]
    public void Parse_DuplicateRootProperty_RejectsDocument()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","format":"certif-buddy","schemaVersion":1,
             "title":"Minimal","cards":[{"question":"Q","answer":"A"}]}
            """));

        StringAssert.Contains(exception.Message, "dupliquée");
        StringAssert.Contains(exception.Message, "$.format");
    }

    [TestMethod]
    public void Parse_DuplicateNestedProperty_RejectsDocument()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Minimal","cards":[
              {"question":"Q","question":"Q2","answer":"A"}
            ]}
            """));

        StringAssert.Contains(exception.Message, "$.cards[0].question");
        StringAssert.Contains(exception.Message, "dupliquée");
    }

    [TestMethod]
    public void Parse_NonObjectRoot_ReportsRootDiagnostic()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("[]"));

        StringAssert.Contains(exception.Message, "$");
        StringAssert.Contains(exception.Message, "objet");
    }

    [TestMethod]
    public void Parse_MalformedJson_ReportsLineAndColumn()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse(
            "{\n\"format\":\"certif-buddy\",\n\"schemaVersion\":1,"));

        StringAssert.Contains(exception.Message, "ligne");
        StringAssert.Contains(exception.Message, "colonne");
    }

    [TestMethod]
    public void Parse_EnglishInvalidVersion_TranslatesDiagnosticAndPreservesJsonPath()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() =>
            _parser.Parse(
                Encoding.UTF8.GetBytes("""
                    {"format":"certif-buddy","schemaVersion":2,"title":"Minimal",
                     "cards":[{"question":"Q","answer":"A"}]}
                    """),
                "en"));

        Assert.AreEqual("$.schemaVersion: version 2 is not supported.", exception.Message);
    }

    [TestMethod]
    public void Parse_InvalidUtf8_ReportsEncodingDiagnostic()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(
            () => _parser.Parse(new byte[] { 0x7B, 0xFF }));

        StringAssert.Contains(exception.Message, "UTF-8");
    }

    [TestMethod]
    public void Parse_UnsupportedVersion_ReportsVersionPath()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","schemaVersion":2,"title":"Minimal",
             "cards":[{"question":"Q","answer":"A"}]}
            """));

        StringAssert.Contains(exception.Message, "$.schemaVersion");
        StringAssert.Contains(exception.Message, "pas prise en charge");
    }

    [TestMethod]
    public void Parse_WrongFormat_ReportsFormatPath()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"other","schemaVersion":1,"title":"Minimal",
             "cards":[{"question":"Q","answer":"A"}]}
            """));

        StringAssert.Contains(exception.Message, "$.format");
    }

    [TestMethod]
    public void Parse_NonIntegerVersion_RejectsSchemaVersion()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","schemaVersion":1.5,"title":"Minimal",
             "cards":[{"question":"Q","answer":"A"}]}
            """));

        StringAssert.Contains(exception.Message, "$.schemaVersion");
        StringAssert.Contains(exception.Message, "entier");
    }

    [TestMethod]
    public void Parse_MissingRootRequiredProperty_ReportsEachMissingPath()
    {
        var cases = new[]
        {
            ("{\"schemaVersion\":1,\"title\":\"M\",\"cards\":[{\"question\":\"Q\",\"answer\":\"A\"}]}", "$.format"),
            ("{\"format\":\"certif-buddy\",\"title\":\"M\",\"cards\":[{\"question\":\"Q\",\"answer\":\"A\"}]}", "$.schemaVersion"),
            ("{\"format\":\"certif-buddy\",\"schemaVersion\":1,\"cards\":[{\"question\":\"Q\",\"answer\":\"A\"}]}", "$.title"),
            ("{\"format\":\"certif-buddy\",\"schemaVersion\":1,\"title\":\"M\"}", "$.cards")
        };

        foreach (var (json, expectedPath) in cases)
        {
            var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse(json));
            StringAssert.Contains(exception.Message, expectedPath);
            StringAssert.Contains(exception.Message, "absent");
        }
    }

    [TestMethod]
    public void Parse_RequiredPropertyWrongType_ReportsPropertyPath()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":42,"schemaVersion":1,"title":"Minimal",
             "cards":[{"question":"Q","answer":"A"}]}
            """));

        StringAssert.Contains(exception.Message, "$.format");
        StringAssert.Contains(exception.Message, "chaîne");
    }

    [TestMethod]
    public void Parse_CardsNotArray_ReportsCardsPath()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Minimal","cards":{}}
            """));

        StringAssert.Contains(exception.Message, "$.cards");
        StringAssert.Contains(exception.Message, "tableau");
    }

    [TestMethod]
    public void Parse_ExplanationWrongType_ReportsCardFieldPath()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Minimal","cards":[
              {"question":"Q","answer":"A","explanation":7}
            ]}
            """));

        StringAssert.Contains(exception.Message, "$.cards[0].explanation");
    }

    [TestMethod]
    public void Parse_CardNotObject_ReportsCardIndex()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Minimal","cards":[
              7
            ]}
            """));

        StringAssert.Contains(exception.Message, "$.cards[0]");
        StringAssert.Contains(exception.Message, "objet");
    }

    [TestMethod]
    public void Parse_TagsNotArray_ReportsTagsPath()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Minimal","cards":[
              {"question":"Q","answer":"A","tags":"tag"}
            ]}
            """));

        StringAssert.Contains(exception.Message, "$.cards[0].tags");
        StringAssert.Contains(exception.Message, "tableau");
    }

    [TestMethod]
    public void Parse_MissingRequiredCardField_ReportsFieldPath()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Minimal",
             "cards":[{"question":"Q"}]}
            """));

        StringAssert.Contains(exception.Message, "$.cards[0].answer");
        StringAssert.Contains(exception.Message, "absent");
    }

    [TestMethod]
    public void Parse_BlankQuestion_PreservesCardForPreviewCorrection()
    {
        var package = Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Minimal",
             "cards":[{"question":" \t","answer":"A"}]}
            """);

        Assert.AreEqual(" \t", package.Cards[0].Question);
        Assert.AreEqual("A", package.Cards[0].Answer);
    }

    [TestMethod]
    public void Parse_BlankAnswer_PreservesCardForPreviewCorrection()
    {
        var package = Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Minimal",
             "cards":[{"question":"Q","answer":"\n"}]}
            """);

        Assert.AreEqual("Q", package.Cards[0].Question);
        Assert.AreEqual("\n", package.Cards[0].Answer);
    }

    [TestMethod]
    public void Parse_EmptyCards_RejectsPackage()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Vide","cards":[]}
            """));

        StringAssert.Contains(exception.Message, "entre 1 et 5000 cartes");
    }

    [TestMethod]
    public void Parse_ExactlyMaximumCards_AcceptsPackage()
    {
        var cards = string.Join(
            ",",
            Enumerable.Range(0, PackageImportParser.MaximumCards)
                .Select(index => $"{{\"question\":\"Q{index}\",\"answer\":\"A{index}\"}}"));
        var package = Parse(
            $"{{\"format\":\"certif-buddy\",\"schemaVersion\":1,\"title\":\"Max\",\"cards\":[{cards}]}}");

        Assert.HasCount(PackageImportParser.MaximumCards, package.Cards);
        Assert.AreEqual("Q4999", package.Cards[^1].Question);
    }

    [TestMethod]
    public void Parse_TooManyCards_RejectsPackageWithoutTruncation()
    {
        var cards = string.Join(
            ",",
            Enumerable.Range(0, PackageImportParser.MaximumCards + 1)
                .Select(index => $"{{\"question\":\"Q{index}\",\"answer\":\"A{index}\"}}"));
        var exception = Assert.ThrowsExactly<PackageImportException>(() => Parse(
            $"{{\"format\":\"certif-buddy\",\"schemaVersion\":1,\"title\":\"Too many\",\"cards\":[{cards}]}}"));

        StringAssert.Contains(exception.Message, "5000");
        StringAssert.Contains(exception.Message, "$.cards");
    }

    [TestMethod]
    public void Parse_ExactlyMaximumFileSize_AcceptsPackage()
    {
        var json = Encoding.UTF8.GetBytes(ValidMinimalJson);
        Array.Resize(ref json, PackageImportParser.MaximumFileSizeBytes);
        Array.Fill(json, (byte)' ', Encoding.UTF8.GetByteCount(ValidMinimalJson), json.Length - Encoding.UTF8.GetByteCount(ValidMinimalJson));

        var package = _parser.Parse(json);

        Assert.AreEqual("Minimal", package.Title);
    }

    [TestMethod]
    public void Parse_FileOneByteOverMaximum_RejectsBeforeParsing()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(
            () => _parser.Parse(new byte[PackageImportParser.MaximumFileSizeBytes + 1]));

        StringAssert.Contains(exception.Message, "50 Mio");
    }

    [TestMethod]
    public void Parse_TitleLengthBoundary_UsesTrimmedUnicodeCharacterCount()
    {
        var maximumTitle = new string('a', 99) + "😀";
        var valid = Parse(FormatPackage(maximumTitle));
        Assert.AreEqual(maximumTitle, valid.Title);

        var tooLongTitle = new string('a', 100) + "😀";
        var exception = Assert.ThrowsExactly<PackageImportException>(
            () => Parse(FormatPackage(tooLongTitle)));
        StringAssert.Contains(exception.Message, "$.title");
    }

    [TestMethod]
    public void Parse_TagLengthBoundary_UsesTrimmedUnicodeCharacterCount()
    {
        var validTag = new string('a', 63) + "😀";
        var valid = Parse(FormatPackage("Tags", $"\"{validTag}\""));
        Assert.AreEqual(validTag, valid.Cards[0].Tags[0]);

        var tooLongTag = new string('a', 64) + "😀";
        var exception = Assert.ThrowsExactly<PackageImportException>(
            () => Parse(FormatPackage("Tags", $"\"{tooLongTag}\"")));
        StringAssert.Contains(exception.Message, "$.cards[0].tags[0]");
    }

    [TestMethod]
    public void Parse_MoreThanTwentyTags_RejectsCard()
    {
        var tags = string.Join(",", Enumerable.Range(0, 21).Select(index => $"\"tag{index}\""));
        var exception = Assert.ThrowsExactly<PackageImportException>(
            () => Parse(FormatPackage("Tags", tags)));

        StringAssert.Contains(exception.Message, "$.cards[0].tags");
        StringAssert.Contains(exception.Message, "20");
    }

    [TestMethod]
    public void Parse_ExactlyTwentyTags_AcceptsAllUniqueTags()
    {
        var tags = string.Join(",", Enumerable.Range(0, 20).Select(index => $"\"tag{index}\""));

        var package = Parse(FormatPackage("Tags", tags));

        Assert.HasCount(20, package.Cards[0].Tags);
        Assert.AreEqual("tag19", package.Cards[0].Tags[^1]);
    }

    [TestMethod]
    public void Parse_NonStringTag_ReportsTagIndex()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(
            () => Parse(FormatPackage("Tags", "42")));

        StringAssert.Contains(exception.Message, "$.cards[0].tags[0]");
    }

    [TestMethod]
    public void Parse_TagBecomesEmptyAfterTrim_RejectsCard()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(
            () => Parse(FormatPackage("Tags", "\"  \"")));

        StringAssert.Contains(exception.Message, "$.cards[0].tags[0]");
    }

    private static string ValidMinimalJson =>
        """{"format":"certif-buddy","schemaVersion":1,"title":"Minimal","cards":[{"question":"Q","answer":"A"}]}""";

    private ImportedPackage Parse(string json)
    {
        return _parser.Parse(Encoding.UTF8.GetBytes(json));
    }

    private static string FormatPackage(string title, string tagJson = "\"tag\"")
    {
        return $$"""
            {"format":"certif-buddy","schemaVersion":1,"title":"{{title}}",
             "cards":[{"question":"Q","answer":"A","tags":[{{tagJson}}]}]}
            """;
    }
}
