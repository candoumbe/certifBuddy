using System.Text;
using System.Text.Json;
using CertifBuddy.Core;
using CertifBuddy.Decks;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class DeckToolTests
{
    private string _root = null!;
    private string Images => Path.Combine(_root, "images");
    private string Source => Path.Combine(_root, "source.yaml");
    private string Compiled => Path.Combine(_root, "deck.bdeck");

    [TestInitialize]
    public void Initialize()
    {
        _root = Path.Combine(Path.GetTempPath(), "CertifBuddy.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Images);
        File.WriteAllBytes(Path.Combine(Images, "image.png"), CardImageTestData.Png);
        File.WriteAllText(Source, """
            schemaVersion: 2
            title: "123"
            language: fr
            cards:
              - instructions: 'Code `{{literal}}` et \*texte\*'
                question: '**Question** {{image}} {{choice}}'
                answer: 'Explication et ``a `tick` {{unknown}}``'
                tags: [one, two]
                elements:
                  - id: image
                    kind: image
                    section: question
                    asset: image.png
                    alt: "true"
                  - id: choice
                    kind: radio
                    section: question
                    label: "Choix"
                    options:
                      - id: a
                        label: "123"
                      - id: b
                        label: "false"
                    expected: a
                  - id: enabled
                    kind: checkbox
                    section: question
                    label: Enabled
                    expected: false
                  - id: result
                    kind: image
                    section: answer
                    asset: image.png
            """, new UTF8Encoding(false));
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_root, recursive: true);

    [TestMethod]
    [DataRow("01")]
    [DataRow("CON")]
    public void Compile_EnrichedAndDecompiledYamlPreserveStringUidsAndImagePaths(string cardUid)
    {
        File.WriteAllText(Source, File.ReadAllText(Source)
            .Replace("title: \"123\"", "uid: \"deck-az_104\"\ntitle: \"123\"", StringComparison.Ordinal)
            .Replace("  - instructions:", $"  - uid: \"{cardUid}\"\n    instructions:", StringComparison.Ordinal)
            + "\n  - uid: \"1\"\n    question: Q\n    answer: A\n");
        var enriched = Path.Combine(_root, "enriched.yaml");
        Success("yaml", "compile", Source, "--images", Images, "--output", Compiled, "--enriched-yaml", enriched);
        var expected = BdeckSerializer.Read(File.ReadAllBytes(Compiled));
        Assert.AreEqual("DECK-AZ_104", expected.Uid);
        CollectionAssert.AreEqual(new[] { cardUid, "1" }, expected.Cards.Select(card => card.Uid).ToArray());
        var enrichedDeck = new DeckV2Parser().CompileFile(enriched, Images);
        CollectionAssert.AreEqual(new[] { cardUid, "1" }, enrichedDeck.Cards.Select(card => card.Uid).ToArray());

        var extracted = Path.Combine(_root, "extracted.yaml");
        var images = Path.Combine(_root, "extracted-images");
        Success("bdeck", "decompile", Compiled, "--output", extracted, "--images", images);
        Assert.IsTrue(File.Exists(Path.Combine(images, cardUid, "IMAGE.png")));
        var recompiled = Path.Combine(_root, "again.bdeck");
        Success("yaml", "compile", extracted, "--images", images, "--output", recompiled);
        Assert.AreEqual(JsonSerializer.Serialize(expected),
            JsonSerializer.Serialize(BdeckSerializer.Read(File.ReadAllBytes(recompiled))));
    }

    [TestMethod]
    public void Compile_EnrichedSourceAndDecompileRecompilePreserveAllContentAndImageBytes()
    {
        var sourceBytes = File.ReadAllBytes(Source);
        var enriched = Path.Combine(_root, "enriched.yaml");
        Success("yaml", "compile", Source, "--images", Images, "--output", Compiled, "--enriched-yaml", enriched);
        var expected = BdeckSerializer.Read(File.ReadAllBytes(Compiled));
        var enrichedDeck = new DeckV2Parser().CompileFile(enriched, Images);
        Assert.AreEqual(expected.Uid, enrichedDeck.Uid);
        Assert.AreEqual(expected.Cards[0].Uid, enrichedDeck.Cards[0].Uid);
        CollectionAssert.AreEqual(sourceBytes, File.ReadAllBytes(Source));

        var yaml = Path.Combine(_root, "extracted", "deck.yaml");
        var images = Path.Combine(_root, "extracted", "images");
        Success("bdeck", "decompile", Compiled, "--output", yaml, "--images", images);
        var extractedNames = Directory.GetFiles(images, "*", SearchOption.AllDirectories);
        Assert.HasCount(2, extractedNames);
        foreach (var image in extractedNames)
        {
            CollectionAssert.AreEqual(CardImageTestData.Png, File.ReadAllBytes(image));
        }

        var recompiled = Path.Combine(_root, "again.bdeck");
        Success("yaml", "compile", yaml, "--images", images, "--output", recompiled);
        var actual = BdeckSerializer.Read(File.ReadAllBytes(recompiled));
        Assert.AreEqual(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(actual));
        Success("bdeck", "validate", Compiled);
    }

    [TestMethod]
    public void Validate_SourceWithoutUidsDoesNotWriteOrModifyAnything()
    {
        var before = Directory.GetFiles(_root, "*", SearchOption.AllDirectories)
            .ToDictionary(path => path, File.ReadAllBytes);
        var modifiedAt = File.GetLastWriteTimeUtc(Source);

        Success("yaml", "validate", Source, "--images", Images);

        CollectionAssert.AreEquivalent(before.Keys.ToArray(), Directory.GetFiles(_root, "*", SearchOption.AllDirectories));
        Assert.AreEqual(modifiedAt, File.GetLastWriteTimeUtc(Source));
        foreach (var (path, contents) in before)
        {
            CollectionAssert.AreEqual(contents, File.ReadAllBytes(path));
        }
    }

    [TestMethod]
    public void Compile_SkipValidationWarnsButCompiledValidationStillRejectsMissingAnswer()
    {
        File.WriteAllText(Source, "schemaVersion: 2\ntitle: Incomplete\ncards:\n  - question: Q");
        var (_, error, code) = Run("yaml", "compile", Source, "--images", Images, "--output", Compiled, "--skip-validation");

        Assert.AreEqual(0, code, error);
        StringAssert.Contains(error, "VALIDATION_SKIPPED");
        Assert.AreEqual(1, Run("bdeck", "validate", Compiled).Code);
    }

    [TestMethod]
    [DataRow("yaml", "validate", "--skip-validation")]
    [DataRow("yaml", "validate", "--force")]
    [DataRow("bdeck", "decompile", "--skip-validation")]
    [DataRow("yaml", "compile", "--validation-only")]
    [DataRow("yaml", "compile", "--unknown")]
    public void Run_RejectsIncompatibleOrUnknownOptionsWithoutOutputs(string family, string verb, string option)
    {
        var result = Run(family, verb, Source, option);

        Assert.AreEqual(2, result.Code);
        Assert.IsFalse(File.Exists(Compiled));
    }

    [TestMethod]
    public void Compile_ExistingSecondaryOutputPreventsPublishingAnyOutput()
    {
        var enriched = Path.Combine(_root, "enriched.yaml");
        File.WriteAllText(enriched, "original");

        Assert.AreEqual(3, Run("yaml", "compile", Source, "--images", Images, "--output", Compiled,
            "--enriched-yaml", enriched).Code);
        Assert.IsFalse(File.Exists(Compiled));
        Assert.AreEqual("original", File.ReadAllText(enriched));
    }

    [TestMethod]
    public void Compile_FailedSecondPublicationRestoresExistingFirstOutputAndLeavesNoTemporaryFiles()
    {
        var enriched = Path.Combine(_root, "enriched.yaml");
        File.WriteAllText(Compiled, "old binary");
        File.WriteAllText(enriched, "old YAML");
        using (var locked = new FileStream(enriched, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var result = Run("yaml", "compile", Source, "--images", Images, "--output", Compiled,
                "--enriched-yaml", enriched, "--force");
            Assert.AreEqual(3, result.Code, result.Error);
        }

        Assert.AreEqual("old binary", File.ReadAllText(Compiled));
        Assert.AreEqual("old YAML", File.ReadAllText(enriched));
        Assert.IsFalse(Directory.GetFiles(_root).Any(path => path.EndsWith(".tmp") || path.EndsWith(".backup")));
    }

    [TestMethod]
    public void Compile_ForceNeverAllowsOverwritingTheSource()
    {
        var original = File.ReadAllBytes(Source);
        Assert.AreEqual(2, Run("yaml", "compile", Source, "--images", Images, "--output", Compiled,
            "--enriched-yaml", Source, "--force").Code);
        CollectionAssert.AreEqual(original, File.ReadAllBytes(Source));
        Assert.IsFalse(File.Exists(Compiled));
    }

    [TestMethod]
    [DataRow("../outside.png")]
    [DataRow("https://example.test/image.png")]
    public void Compile_SkipValidationDoesNotBypassImagePathChecks(string asset)
    {
        File.WriteAllText(Source, File.ReadAllText(Source).Replace("asset: image.png", "asset: " + asset));
        Assert.AreEqual(1, Run("yaml", "compile", Source, "--images", Images, "--output", Compiled,
            "--skip-validation").Code);
        Assert.IsFalse(File.Exists(Compiled));
    }

    [TestMethod]
    public void Decompile_ForceKeepsStableImageNamesAndPreservesUnrelatedFiles()
    {
        Success("yaml", "compile", Source, "--images", Images, "--output", Compiled);
        var yaml = Path.Combine(_root, "extracted.yaml");
        var images = Path.Combine(_root, "extracted-images");
        Success("bdeck", "decompile", Compiled, "--output", yaml, "--images", images);
        var names = Directory.GetFiles(images, "*", SearchOption.AllDirectories);
        var sentinel = Path.Combine(images, "unrelated.txt");
        File.WriteAllText(sentinel, "keep");

        Success("bdeck", "decompile", Compiled, "--output", yaml, "--images", images, "--force");

        CollectionAssert.AreEquivalent(names.Append(sentinel).ToArray(),
            Directory.GetFiles(images, "*", SearchOption.AllDirectories));
        Assert.AreEqual("keep", File.ReadAllText(sentinel));
    }

    [TestMethod]
    public void Compile_RejectsImageJunctionsEvenWhenBusinessValidationIsSkipped()
    {
        var link = Path.Combine(_root, "linked-images");
        using (var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = Environment.GetEnvironmentVariable("ComSpec")!,
            Arguments = $"/c mklink /J \"{link}\" \"{Images}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        })!)
        {
            var diagnostics = process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.AreEqual(0, process.ExitCode, diagnostics);
        }

        try
        {
            var result = Run("yaml", "compile", Source, "--images", link, "--output", Compiled, "--skip-validation");
            Assert.AreEqual(1, result.Code, result.Error);
            StringAssert.Contains(result.Error, "IMAGE_LINK_FORBIDDEN");
            StringAssert.Contains(result.Error, "symbolique");
            Assert.IsFalse(File.Exists(Compiled));
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    [TestMethod]
    public void Compile_LegacyIsExplicitAndCanProduceRecompilableEnrichedYaml()
    {
        var json = Path.Combine(_root, "legacy.json");
        File.WriteAllText(json, """
            {"format":"certif-buddy","schemaVersion":1,"title":"Legacy","cards":[
              {"question":"*plain* {{id}} `code`","answer":"A","explanation":"Explanation","language":"fr"}
            ]}
            """);
        Assert.AreEqual(2, Run("yaml", "compile", json, "--images", Images, "--output", Compiled).Code);
        var enriched = Path.Combine(_root, "legacy.yaml");
        Success("legacy", "convert", json, "--output", Compiled, "--enriched-yaml", enriched, "--images", Images);
        var expected = BdeckSerializer.Read(File.ReadAllBytes(Compiled));
        var again = Path.Combine(_root, "legacy-again.bdeck");
        Success("yaml", "compile", enriched, "--images", Images, "--output", again);
        Assert.AreEqual(JsonSerializer.Serialize(expected),
            JsonSerializer.Serialize(BdeckSerializer.Read(File.ReadAllBytes(again))));
    }

    [TestMethod]
    public void Compile_LegacySkipValidationOmitsPresenceChecksButNotFieldTypes()
    {
        var json = Path.Combine(_root, "legacy.json");
        File.WriteAllText(json, """
            {"format":"certif-buddy","schemaVersion":1,"title":"Incomplete",
             "cards":[{"question":"","answer":""}]}
            """);
        Assert.AreEqual(1, Run("legacy", "convert", json, "--output", Compiled).Code);
        Assert.IsFalse(File.Exists(Compiled));

        var result = Run("legacy", "convert", json, "--output", Compiled, "--skip-validation");
        Assert.AreEqual(0, result.Code, result.Error);
        StringAssert.Contains(result.Error, "VALIDATION_SKIPPED");
        Assert.AreEqual(1, Run("bdeck", "validate", Compiled).Code);

        var compiledBytes = File.ReadAllBytes(Compiled);
        File.WriteAllText(json, """
            {"format":"certif-buddy","schemaVersion":1,"title":"Invalid",
             "cards":[{"question":"Q","answer":42}]}
            """);
        Assert.AreEqual(1, Run("legacy", "convert", json, "--output", Compiled,
            "--skip-validation", "--force").Code);
        CollectionAssert.AreEqual(compiledBytes, File.ReadAllBytes(Compiled));
    }

    private void Success(params string[] args)
    {
        var result = Run(args);
        Assert.AreEqual(0, result.Code, result.Error);
    }

    private static (string Output, string Error, int Code) Run(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = DeckTool.Run(args, output, error);
        return (output.ToString(), error.ToString(), code);
    }
}
