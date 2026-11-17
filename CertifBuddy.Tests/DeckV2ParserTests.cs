using System.Text;
using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class DeckV2ParserTests
{
    private string _imageDirectory = null!;
    private readonly DeckV2Parser _parser = new();

    [TestInitialize]
    public void Initialize()
    {
        _imageDirectory = Path.Combine(
            Path.GetTempPath(),
            "CertifBuddy.Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_imageDirectory);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_imageDirectory))
        {
            Directory.Delete(_imageDirectory, recursive: true);
        }
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("layout: stacked")]
    [DataRow("layout: inline")]
    public void RadioLayout_SurvivesCompilationAndDecompilation(string layout)
    {
        var deck = Parse($$"""
            schemaVersion: 2
            title: Deck
            cards:
              - question: Q
                elements:
                  - id: choice
                    kind: radio
                    section: question
                    {{layout}}
                    expected: a
                    options:
                      - { id: a, label: First }
                      - { id: b, label: Second }
            """);
        var expected = layout == "layout: inline" ? DeckRadioLayout.Inline : DeckRadioLayout.Stacked;
        Assert.AreEqual(expected, ((DeckChoiceControlV2)deck.Cards[0].Elements[0]).Layout);
        var compiled = BdeckSerializer.Read(BdeckSerializer.Write(deck));
        Assert.AreEqual(expected, ((DeckChoiceControlV2)compiled.Cards[0].Elements[0]).Layout);
        var yaml = DeckYamlSerializer.Write(compiled);
        StringAssert.Contains(Encoding.UTF8.GetString(yaml),
            expected == DeckRadioLayout.Inline ? "layout: inline" : "layout: stacked");
        Assert.AreEqual(expected, ((DeckChoiceControlV2)_parser.Parse(yaml, _imageDirectory)
            .Cards[0].Elements[0]).Layout);

        if (layout.Length == 0)
        {
            VerifyCompiledLayout(deck, null, DeckRadioLayout.Stacked);
            VerifyCompiledLayout(deck, "horizontal", null);
        }
    }

    private static void VerifyCompiledLayout(DeckV2 deck, string? layout, DeckRadioLayout? expected)
    {
        using var buffer = new MemoryStream();
        buffer.Write(BdeckSerializer.Write(deck));
        using (var archive = new System.IO.Compression.ZipArchive(
            buffer, System.IO.Compression.ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = archive.GetEntry("manifest.json")!;
            System.Text.Json.Nodes.JsonNode manifest;
            using (var stream = entry.Open())
            {
                manifest = System.Text.Json.Nodes.JsonNode.Parse(stream)!;
            }

            var element = (System.Text.Json.Nodes.JsonObject)manifest["cards"]![0]!["elements"]![0]!;
            if (layout is null)
            {
                element.Remove("layout");
            }
            else
            {
                element["layout"] = layout;
            }

            entry.Delete();
            using var output = archive.CreateEntry("manifest.json").Open();
            using var writer = new System.Text.Json.Utf8JsonWriter(output);
            manifest.WriteTo(writer);
        }

        if (expected is { } expectedLayout)
        {
            var restored = BdeckSerializer.Read(buffer.ToArray());
            Assert.AreEqual(expectedLayout, ((DeckChoiceControlV2)restored.Cards[0].Elements[0]).Layout);
        }
        else
        {
            var exception = Assert.ThrowsExactly<InvalidDataException>(() => BdeckSerializer.Read(buffer.ToArray()));
            Assert.AreEqual("ELEMENT_INVALID", DeckDiagnostics.Get(exception)!.Code);
        }
    }

    [TestMethod]
    [DataRow("radio", "horizontal")]
    [DataRow("radio", "Inline")]
    [DataRow("select", "inline")]
    [DataRow("select", "stacked")]
    [DataRow("checkbox", "inline")]
    public void Parse_RejectsInvalidOrInapplicableRadioLayout(string kind, string layout)
    {
        var yaml = Encoding.UTF8.GetBytes($$"""
            schemaVersion: 2
            title: Deck
            cards:
              - question: Q
                answer: A
                elements:
                  - id: choice
                    kind: {{kind}}
                    section: question
                    label: Choice
                    layout: {{layout}}
                    options:
                      - { id: a, label: First }
                      - { id: b, label: Second }
            """);
        foreach (var validateBusiness in new[] { true, false })
        {
            Assert.ThrowsExactly<DeckSourceException>(() =>
                _parser.Parse(yaml, _imageDirectory, validateBusiness));
        }
    }

    [TestMethod]
    [DataRow(DeckElementKind.Radio, (DeckRadioLayout)42)]
    [DataRow(DeckElementKind.Select, DeckRadioLayout.Inline)]
    public void Write_RejectsInvalidRadioLayoutsEvenWithoutBusinessValidation(
        DeckElementKind kind, DeckRadioLayout layout)
    {
        var deck = new DeckV2("DECK", "Deck", null,
            [new DeckCardV2("CARD", null, "Q", null,
                [new DeckChoiceControlV2("CHOICE", kind, null,
                    [new DeckOptionV2("A", "First"), new DeckOptionV2("B", "Second")], "A", layout)], [])]);
        var exception = Assert.ThrowsExactly<InvalidDataException>(() =>
            BdeckSerializer.Write(deck, validateBusiness: false));
        Assert.AreEqual("ELEMENT_INVALID", DeckDiagnostics.Get(exception)!.Code);
    }

    [TestMethod]
    public void Read_NormalizesPreviouslyCompiledGuidUidsWithoutLosingTheirImages()
    {
        const string deckUid = "a11b57aa-fc23-4f85-91a6-f4342ad3b521";
        const string cardUid = "b22b57aa-fc23-4f85-91a6-f4342ad3b522";
        var deck = new DeckV2(deckUid, "Legacy compiled", null,
        [
            new DeckCardV2(cardUid, null, "Q", "A",
                [new DeckImageV2("IMAGE", DeckSection.Question, "image.png", null, CardImageTestData.Png)], [])
        ]);
        using var buffer = new MemoryStream();
        buffer.Write(BdeckSerializer.Write(deck));
        using (var archive = new System.IO.Compression.ZipArchive(
            buffer, System.IO.Compression.ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = archive.GetEntry("manifest.json")!;
            System.Text.Json.Nodes.JsonNode manifest;
            using (var stream = entry.Open())
            {
                manifest = System.Text.Json.Nodes.JsonNode.Parse(stream)!;
            }

            var oldImagePath = $"images/{cardUid}/IMAGE.bin";
            manifest["uid"] = deckUid;
            manifest["cards"]![0]!["uid"] = cardUid;
            manifest["cards"]![0]!["elements"]![0]!["asset"] = oldImagePath;
            archive.GetEntry($"images/{cardUid.ToUpperInvariant()}/IMAGE.bin")!.Delete();
            using (var image = archive.CreateEntry(oldImagePath).Open())
            {
                image.Write(CardImageTestData.Png);
            }

            entry.Delete();
            using var output = archive.CreateEntry("manifest.json").Open();
            using var writer = new System.Text.Json.Utf8JsonWriter(output);
            manifest.WriteTo(writer);
        }

        var restored = BdeckSerializer.Read(buffer.ToArray());
        Assert.AreEqual(deckUid.ToUpperInvariant(), restored.Uid);
        Assert.AreEqual(cardUid.ToUpperInvariant(), restored.Cards[0].Uid);
        CollectionAssert.AreEqual(CardImageTestData.Png,
            Assert.IsInstanceOfType<DeckImageV2>(restored.Cards[0].Elements.Single()).ImageData);
    }

    [TestMethod]
    public void Parse_NormalizesStringUidsAndPreservesDistinctNumericStrings()
    {
        var deck = Parse("""
            schemaVersion: 2
            uid: "deck-az_104"
            title: Deck
            cards:
              - uid: "1"
                question: Q
                answer: A
              - uid: "01"
                question: Q
                answer: A
              - uid: "cArd_2"
                question: Q
                answer: A
            """);

        Assert.AreEqual("DECK-AZ_104", deck.Uid);
        CollectionAssert.AreEqual(new[] { "1", "01", "CARD_2" }, deck.Cards.Select(card => card.Uid).ToArray());
        var compiled = BdeckSerializer.Read(BdeckSerializer.Write(deck));
        var restored = _parser.Parse(DeckYamlSerializer.Write(compiled), _imageDirectory);
        Assert.AreEqual(deck.Uid, restored.Uid);
        CollectionAssert.AreEqual(deck.Cards.Select(card => card.Uid).ToArray(),
            restored.Cards.Select(card => card.Uid).ToArray());
    }

    [TestMethod]
    [DataRow("1")]
    [DataRow("01")]
    [DataRow("true")]
    [DataRow("null")]
    [DataRow("\"\"")]
    [DataRow("\"_bad\"")]
    [DataRow("\"bad-\"")]
    [DataRow("\"é\"")]
    [DataRow("\"a/b\"")]
    [DataRow("\"a b\"")]
    public void Parse_RejectsInvalidOrNonStringUidsAtEitherScope(string value)
    {
        foreach (var deckScope in new[] { true, false })
        {
            var source = "schemaVersion: 2\ntitle: Deck\n"
                + (deckScope ? $"uid: {value}\n" : string.Empty)
                + "cards:\n  - question: Q\n    answer: A\n"
                + (deckScope ? string.Empty : $"    uid: {value}\n");

            var exception = Assert.ThrowsExactly<DeckSourceException>(() =>
                _parser.Parse(Encoding.UTF8.GetBytes(source), _imageDirectory, validateBusiness: false));
            Assert.AreEqual(deckScope ? "$.uid" : "$.cards[0].uid", exception.Path);
        }
    }

    [TestMethod]
    public void ParseAndValidate_RejectCaseInsensitiveCardUidCollisions()
    {
        var exception = Assert.ThrowsExactly<DeckSourceException>(() => Parse("""
            schemaVersion: 2
            uid: "deck"
            title: Deck
            cards:
              - uid: "card-a"
                question: Q
                answer: A
              - uid: "CARD-A"
                question: Q
                answer: A
            """));
        StringAssert.Contains(exception.Message, "dupliqué");

        var deck = new DeckV2("DECK", "Deck", null,
        [
            new DeckCardV2("card-a", null, "Q", "A", [], []),
            new DeckCardV2("CARD-A", null, "Q", "A", [], [])
        ]);
        var validation = Assert.ThrowsExactly<InvalidDataException>(() =>
            BdeckSerializer.Write(deck, validateBusiness: false));
        StringAssert.Contains(validation.Message, "dupliqué");
    }

    [TestMethod]
    public void Parse_SkipBusinessValidationStillProducesCanonicalIdsButImportRejectsMissingContent()
    {
        var source = Encoding.UTF8.GetBytes("""
            schemaVersion: 2
            title: Incomplete
            cards:
              - elements:
                  - id: enabled
                    kind: checkbox
                    section: question
                    label: Enabled
            """);

        Assert.ThrowsExactly<DeckSourceException>(() => _parser.Parse(source, _imageDirectory));
        var deck = _parser.Parse(source, _imageDirectory, validateBusiness: false);
        Assert.AreEqual("ENABLED", deck.Cards[0].Elements.Single().Id);
        Assert.IsTrue(Guid.TryParseExact(deck.Uid, "D", out _));
        Assert.AreEqual(deck.Uid.ToUpperInvariant(), deck.Uid);
        Assert.IsTrue(Guid.TryParseExact(deck.Cards[0].Uid, "D", out _));
        Assert.AreEqual(deck.Cards[0].Uid.ToUpperInvariant(), deck.Cards[0].Uid);
        var compiled = BdeckSerializer.Write(deck, validateBusiness: false);
        Assert.ThrowsExactly<InvalidDataException>(() => BdeckSerializer.Read(compiled));
    }

    [TestMethod]
    [DataRow("question: '{{unknown}}'")]
    [DataRow("question: !custom value")]
    [DataRow("question: 123")]
    [DataRow("question: true")]
    [DataRow("question: Q\n    answer: A\n    answer: B")]
    public void Parse_SkipBusinessValidationNeverBypassesStructureOrReferenceChecks(string fields)
    {
        var source = Encoding.UTF8.GetBytes("schemaVersion: 2\ntitle: Invalid\ncards:\n  - " + fields);

        Assert.ThrowsExactly<DeckSourceException>(() =>
            _parser.Parse(source, _imageDirectory, validateBusiness: false));
    }

    [TestMethod]
    public void Parse_RejectsExcessiveDepthBeforeBuildingTheYamlGraph()
    {
        var source = Encoding.UTF8.GetBytes(new string('[', 1000) + "x" + new string(']', 1000));

        var exception = Assert.ThrowsExactly<DeckSourceException>(() =>
            _parser.Parse(source, _imageDirectory, validateBusiness: false));
        StringAssert.Contains(exception.Message, "profondeur");
    }

    [TestMethod]
    public void Read_RejectsCompiledControlInAnswerInsteadOfSilentlyMovingIt()
    {
        var deck = Parse("""
            schemaVersion: 2
            title: Deck
            cards:
              - question: Q
                elements:
                  - id: enabled
                    kind: checkbox
                    section: question
                    label: Enabled
                    expected: true
            """);
        using var buffer = new MemoryStream();
        buffer.Write(BdeckSerializer.Write(deck));
        using (var archive = new System.IO.Compression.ZipArchive(
            buffer, System.IO.Compression.ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = archive.GetEntry("manifest.json")!;
            System.Text.Json.Nodes.JsonNode manifest;
            using (var stream = entry.Open())
            {
                manifest = System.Text.Json.Nodes.JsonNode.Parse(stream)!;
            }

            manifest["cards"]![0]!["elements"]![0]!["section"] = "answer";
            entry.Delete();
            using var output = archive.CreateEntry("manifest.json").Open();
            using var writer = new System.Text.Json.Utf8JsonWriter(output);
            manifest.WriteTo(writer);
        }

        Assert.ThrowsExactly<InvalidDataException>(() => BdeckSerializer.Read(buffer.ToArray()));
    }

    [TestMethod]
    public void Parse_NormalizesElementReferencesAndGeneratesAnswerFromExpectedControls()
    {
        var deck = Parse("""
            schemaVersion: 2
            title: Deck v2
            language: fr
            cards:
              - question: "Le service adapté est {{storage}}."
                elements:
                  - id: storage
                    kind: select
                    section: question
                    options:
                      - id: blob
                        label: Stockage Blob
                      - id: files
                        label: Azure Files
                    expected: blob
            """);

        Assert.AreEqual("fr", deck.Language);
        Assert.AreEqual("{{STORAGE}}", deck.Cards[0].Question!.Split(' ')[4].TrimEnd('.'));
        Assert.IsNull(deck.Cards[0].Answer);
        Assert.AreEqual("STORAGE", deck.Cards[0].Elements.Single().Id);
        DeckV2Validator.Validate(deck);
        var decoded = BdeckSerializer.Read(BdeckSerializer.Write(deck));
        Assert.AreEqual(deck.Uid, decoded.Uid);
        Assert.AreEqual(deck.Title, decoded.Title);
        Assert.AreEqual(deck.Language, decoded.Language);
        Assert.AreEqual(deck.Cards[0].Uid, decoded.Cards[0].Uid);
        Assert.AreEqual(deck.Cards[0].Question, decoded.Cards[0].Question);
        var expectedControl = Assert.IsInstanceOfType<DeckChoiceControlV2>(deck.Cards[0].Elements.Single());
        var actualControl = Assert.IsInstanceOfType<DeckChoiceControlV2>(decoded.Cards[0].Elements.Single());
        Assert.AreEqual(expectedControl.Id, actualControl.Id);
        Assert.AreEqual(expectedControl.Expected, actualControl.Expected);
        CollectionAssert.AreEqual(expectedControl.Options.ToArray(), actualControl.Options.ToArray());
    }

    [TestMethod]
    public void Parse_ControlsOnlyQuestionWithExplicitAnswerIsValid()
    {
        var deck = Parse("""
            schemaVersion: 2
            title: Cases
            cards:
              - answer: "La première affirmation est correcte."
                elements:
                  - id: first
                    kind: checkbox
                    section: question
                    label: "Première affirmation"
                    expected: true
                  - id: second
                    kind: checkbox
                    section: question
                    label: "Deuxième affirmation"
            """);

        Assert.IsNull(deck.Cards[0].Question);
        Assert.HasCount(2, deck.Cards[0].Elements);
    }

    [TestMethod]
    public void Parse_RejectsCaseInsensitiveDuplicateElementIds()
    {
        var exception = Assert.ThrowsExactly<DeckSourceException>(() => Parse("""
            schemaVersion: 2
            title: Doublons
            cards:
              - question: Q
                answer: A
                elements:
                  - id: storage
                    kind: checkbox
                    section: question
                    label: Stockage
                  - id: STORAGE
                    kind: checkbox
                    section: question
                    label: Stockage
            """));

        StringAssert.Contains(exception.Message, "dupliqué");
    }

    [TestMethod]
    public void Parse_EmbedsImagesInTheCompiledDeckWithoutChangingTheirBytes()
    {
        var imagePath = Path.Combine(_imageDirectory, "diagram.png");
        File.WriteAllBytes(imagePath, CardImageTestData.Png);
        var deck = Parse("""
            schemaVersion: 2
            title: Deck avec image
            cards:
              - question: "{{diagram}}"
                answer: "Image affichée."
                elements:
                  - id: diagram
                    kind: image
                    section: question
                    asset: diagram.png
            """);

        var expectedImage = deck.Cards[0].Elements.OfType<DeckImageV2>().Single();
        var compiled = BdeckSerializer.Read(BdeckSerializer.Write(deck));
        var actualImage = compiled.Cards[0].Elements.OfType<DeckImageV2>().Single();

        CollectionAssert.AreEqual(expectedImage.ImageData, actualImage.ImageData);
    }

    [TestMethod]
    public void Parse_RejectsUnknownReferencesAndUnsupportedYAMLAliases()
    {
        var unknownReference = Assert.ThrowsExactly<DeckSourceException>(() => Parse("""
            schemaVersion: 2
            title: Référence
            cards:
              - question: "{{missing}}"
                answer: A
            """));
        StringAssert.Contains(unknownReference.Message, "ne correspond à aucun élément");

        var alias = Assert.ThrowsExactly<DeckSourceException>(() => Parse("""
            schemaVersion: 2
            title: Alias
            defaults: &defaults
              question: Q
              answer: A
            cards:
              - *defaults
            """));
        StringAssert.Contains(alias.Message, "alias YAML");
    }

    [TestMethod]
    public void Parse_RejectsExplicitYamlTags()
    {
        var exception = Assert.ThrowsExactly<DeckSourceException>(() => Parse("""
            schemaVersion: 2
            title: !custom Deck
            cards:
              - question: Q
                answer: A
            """));

        StringAssert.Contains(exception.Message, "tags YAML explicites");
    }

    [TestMethod]
    public void Parse_CodeAndEscapedReferencesRemainLiteralThroughCompiledRoundTrip()
    {
        var deck = Parse("""
            schemaVersion: 2
            title: Literal
            cards:
              - instructions: '`{{unknown}}` \{{example}}'
                question: '`` `tick` {{choice}} {{unknown}} **plain** `` \{{choice}} {{choice}}'
                answer: '`** **`'
                elements:
                  - id: choice
                    kind: checkbox
                    section: question
                    label: Choice
                    expected: true
            """);

        const string expected = """`` `tick` {{choice}} {{unknown}} **plain** `` \{{choice}} {{CHOICE}}""";
        Assert.AreEqual(expected, deck.Cards[0].Question);
        var compiled = BdeckSerializer.Read(BdeckSerializer.Write(deck));
        Assert.AreEqual(expected, compiled.Cards[0].Question);
        Assert.AreEqual(deck.Cards[0].Instructions, compiled.Cards[0].Instructions);
        Assert.AreEqual("`** **`", compiled.Cards[0].Answer);
    }

    [TestMethod]
    [DataRow(@"\\{{missing}}")]
    [DataRow("`literal` {{missing}}")]
    [DataRow("`line\n{{missing}}`")]
    public void Parse_StillRejectsRealReferencesOutsideCode(string question)
    {
        var yaml = "schemaVersion: 2\ntitle: Invalid\ncards:\n  - question: "
            + System.Text.Json.JsonSerializer.Serialize(question) + "\n    answer: A";

        Assert.ThrowsExactly<DeckSourceException>(() => Parse(yaml));
    }

    [TestMethod]
    public void Parse_RejectsAnswerWithoutExplicitContentOrCompleteExpectedValues()
    {
        var exception = Assert.ThrowsExactly<DeckSourceException>(() => Parse("""
            schemaVersion: 2
            title: Réponse manquante
            cards:
              - question: Q
                elements:
                  - id: choice
                    kind: radio
                    section: question
                    options:
                      - id: a
                        label: A
                      - id: b
                        label: B
            """));

        StringAssert.Contains(exception.Message, "$.cards[0].answer");
    }

    private DeckV2 Parse(string yaml) =>
        _parser.Parse(Encoding.UTF8.GetBytes(yaml), _imageDirectory);
}
