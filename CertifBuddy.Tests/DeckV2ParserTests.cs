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
