using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class DeckCliAcceptanceTests
{
    private const string ValidYaml = "schemaVersion: 2\nuid: ROOT\ntitle: Deck\ncards:\n  - uid: Q1\n    question: Q\n    answer: A\n";
    private string _root = null!;
    private string Source => Path.Combine(_root, "source.yaml");
    private string Images => Path.Combine(_root, "images");
    private string Compiled => Path.Combine(_root, "deck.bdeck");
    private string Legacy => Path.Combine(_root, "legacy.json");

    [TestInitialize]
    public void Initialize()
    {
        _root = Path.Combine(Path.GetTempPath(), "CertifBuddy CLI acceptance", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Images);
        File.WriteAllText(Source, ValidYaml);
        File.WriteAllBytes(Path.Combine(Images, "image.png"), CardImageTestData.Png);
        File.WriteAllBytes(Path.Combine(Images, "unknown.png"), [1, 2, 3]);
        File.WriteAllBytes(Path.Combine(Images, "broken.png"), [0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10]);
        File.WriteAllBytes(Path.Combine(Images, "empty.png"), []);
        File.WriteAllBytes(Path.Combine(Images, "image.gif"), CardImageTestData.Png);
        File.WriteAllText(Legacy, """
            {"format":"certif-buddy","schemaVersion":1,"title":"Legacy","cards":[{"question":"Q","answer":"A","language":"fr"}]}
            """);
        File.WriteAllBytes(Compiled, BdeckSerializer.Write(new DeckV2Parser().CompileFile(Source, Images)));
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_root, recursive: true);

    public static IEnumerable<object[]> InvalidYaml()
    {
        yield return ["YAML_SYNTAX_INVALID", "schemaVersion: ["];
        yield return ["YAML_SYNTAX_INVALID", ""];
        yield return ["YAML_SYNTAX_INVALID", ValidYaml + "---\na: b"];
        yield return ["YAML_ALIAS_UNSUPPORTED", ValidYaml.Replace("title: Deck", "title: &name Deck")];
        yield return ["YAML_ALIAS_UNSUPPORTED", ValidYaml.Replace("title: Deck", "title: *name")];
        yield return ["YAML_TAG_UNSUPPORTED", ValidYaml.Replace("title: Deck", "title: !!str Deck")];
        yield return ["YAML_DEPTH_EXCEEDED", new string('[', 65) + new string(']', 65)];
        yield return ["YAML_STRUCTURE_INVALID", "[a, b]"];
        yield return ["YAML_SYNTAX_INVALID", ValidYaml.Replace("schemaVersion: 2", "schemaVersion: 2\nschemaVersion: 2")];
        yield return ["YAML_FIELD_MISSING", ValidYaml.Replace("schemaVersion: 2\n", "")];
        yield return ["YAML_FIELD_UNKNOWN", ValidYaml + "    unknown: value\n"];
        yield return ["YAML_VALUE_TYPE_INVALID", ValidYaml.Replace("uid: Q1", "uid: 1")];
        yield return ["YAML_VALUE_EMPTY", ValidYaml + Checkbox("''")];
        yield return ["FIELD_TOO_LONG", ValidYaml.Replace("question: Q", "question: " + new string('a', 100_001))];
        yield return ["SCHEMA_VERSION_UNSUPPORTED", ValidYaml.Replace("schemaVersion: 2", "schemaVersion: 3")];
        yield return ["DECK_TITLE_INVALID", ValidYaml.Replace("title: Deck", "title: ''")];
        yield return ["DECK_LANGUAGE_INVALID", ValidYaml.Replace("title: Deck", "title: Deck\nlanguage: not_a_language")];
        yield return ["DECK_CARD_COUNT_INVALID", "schemaVersion: 2\ntitle: Deck\ncards: []"];
        yield return ["UID_INVALID", ValidYaml.Replace("uid: Q1", "uid: _q")];
        yield return ["UID_DUPLICATE", ValidYaml + "  - uid: q1\n    question: Q\n    answer: A\n"];
        yield return ["IDENTIFIER_INVALID", ValidYaml + Checkbox("Choice").Replace("id: C", "id: _c")];
        yield return ["IDENTIFIER_DUPLICATE", ValidYaml + Checkbox("Choice") + "      - id: c\n        kind: checkbox\n        section: question\n        label: Other\n"];
        yield return ["ELEMENT_COUNT_INVALID", ValidYaml + "    elements:\n" + string.Concat(Enumerable.Range(0, 101)
            .Select(index => $"      - id: E{index}\n        kind: checkbox\n        section: question\n        label: Choice\n"))];
        yield return ["ELEMENT_KIND_UNSUPPORTED", ValidYaml + Checkbox("Choice").Replace("kind: checkbox", "kind: other")];
        yield return ["ELEMENT_SECTION_INVALID", ValidYaml + Checkbox("Choice").Replace("section: question", "section: answer")];
        yield return ["OPTION_COUNT_INVALID", ValidYaml + Choice().Replace("          - id: B\n            label: Second\n", "")];
        yield return ["OPTION_LABEL_INVALID", ValidYaml + Choice().Replace("label: Second", "label: ''")];
        yield return ["EXPECTED_OPTION_UNKNOWN", ValidYaml + Choice().Replace("expected: A", "expected: UNKNOWN")];
        yield return ["TAG_INVALID", ValidYaml + "    tags: ['']\n"];
        yield return ["QUESTION_EMPTY", ValidYaml.Replace("question: Q", "question: '   '")];
        yield return ["ANSWER_UNAVAILABLE", ValidYaml.Replace("    answer: A\n", "")];
        yield return ["MARKDOWN_REFERENCE_MALFORMED", ValidYaml.Replace("question: Q", "question: '{{'")];
        yield return ["MARKDOWN_REFERENCE_MALFORMED", ValidYaml.Replace("question: Q", "question: '{{bad id}}'")];
        yield return ["REFERENCE_UNKNOWN", ValidYaml.Replace("question: Q", "question: '{{UNKNOWN}}'")];
        yield return ["REFERENCE_SECTION_MISMATCH", ValidYaml.Replace("answer: A", "answer: '{{C}}'") + Checkbox("Choice")];
        yield return ["REFERENCE_DUPLICATE", ValidYaml.Replace("question: Q", "question: '{{C}} {{c}}'") + Checkbox("Choice")];
        yield return ["INSTRUCTIONS_REFERENCE_FORBIDDEN", ValidYaml + "    instructions: '{{C}}'\n" + Checkbox("Choice")];
        yield return ["IMAGE_PATH_INVALID", ValidYaml + Image("https://example.test/image.png")];
        yield return ["IMAGE_PATH_OUTSIDE_ROOT", ValidYaml + Image("../outside.png")];
        yield return ["IMAGE_NOT_FOUND", ValidYaml + Image("missing.png")];
        yield return ["IMAGE_FORMAT_UNSUPPORTED", ValidYaml + Image("image.gif")];
        yield return ["IMAGE_FORMAT_UNSUPPORTED", ValidYaml + Image("unknown.png")];
        yield return ["IMAGE_SIZE_INVALID", ValidYaml + Image("empty.png")];
        yield return ["IMAGE_INVALID", ValidYaml + Image("broken.png")];
    }

    [TestMethod]
    [DynamicData(nameof(InvalidYaml))]
    public void YamlDiagnostics_AreStableAndReturnOneJsonError(string code, string yaml)
    {
        File.WriteAllText(Source, yaml);
        Failure(1, code, "yaml", "validate", Source, "-i", Images);
    }

    public static IEnumerable<object[]> UsageErrors()
    {
        yield return ["USAGE_FAMILY_UNKNOWN", new[] { "compile", "source.yaml" }];
        yield return ["USAGE_FAMILY_UNKNOWN", new[] { "validate", "source.yaml" }];
        yield return ["USAGE_FAMILY_UNKNOWN", new[] { "decompile", "source.bdeck" }];
        yield return ["USAGE_FAMILY_UNKNOWN", new[] { "wat" }];
        yield return ["USAGE_VERB_UNKNOWN", new[] { "yaml" }];
        yield return ["USAGE_VERB_UNKNOWN", new[] { "yaml", "check" }];
        yield return ["USAGE_INPUT_REQUIRED", new[] { "bdeck", "info" }];
        yield return ["USAGE_OPTION_UNKNOWN", new[] { "yaml", "compile", "source.yaml", "--legacy" }];
        yield return ["USAGE_OPTION_UNKNOWN", new[] { "bdeck", "validate", "source.bdeck", "--wat" }];
        yield return ["USAGE_OPTION_DUPLICATE", new[] { "text", "escape", "-o", "one", "--output", "two" }];
        yield return ["USAGE_OPTION_VALUE_MISSING", new[] { "text", "escape", "-o" }];
        yield return ["USAGE_OPTION_VALUE_MISSING", new[] { "text", "code", "--tab-size", "--no-slots" }];
        yield return ["USAGE_OPTION_VALUE_INVALID", new[] { "text", "code", "--tab-size", "17" }];
        yield return ["USAGE_OPTION_VALUE_INVALID", new[] { "text", "code", "--tab-size", "-1" }];
        yield return ["USAGE_OPTION_VALUE_INVALID", new[] { "text", "code", "--tab-size", "oops" }];
        yield return ["USAGE_OPTION_VALUE_INVALID", new[] { "bdeck", "info", "one", "two" }];
        yield return ["USAGE_OPTION_VALUE_INVALID", new[] { "legacy", "validate", "deck.json", "--language", "not_a_tag" }];
        yield return ["USAGE_OPTION_REQUIRED", new[] { "yaml", "validate", "source.yaml" }];
        yield return ["USAGE_OPTION_REQUIRED", new[] { "legacy", "convert", "source.json" }];
        yield return ["USAGE_OPTION_INCOMPATIBLE", new[] { "legacy", "validate", "source.json", "--skip-validation" }];
        yield return ["USAGE_OPTION_INCOMPATIBLE", new[] { "legacy", "validate", "source.json", "--images", "images" }];
        yield return ["USAGE_OPTION_INCOMPATIBLE", new[] { "legacy", "convert", "source.json", "-o", "deck.bdeck", "-i", "images" }];
        yield return ["USAGE_OPTION_INCOMPATIBLE", new[] { "text", "render", "--output", "text.txt" }];
        yield return ["USAGE_EXTENSION_MISMATCH", new[] { "bdeck", "info", "source.yaml" }];
        yield return ["USAGE_EXTENSION_MISMATCH", new[] { "yaml", "validate", "source.json", "-i", "images" }];
        yield return ["USAGE_EXTENSION_MISMATCH", new[] { "legacy", "validate", "source.bdeck" }];
        yield return ["USAGE_OPTION_VALUE_INVALID", new[] { "text", "escape", @"\\server\share\source.txt" }];
    }

    [TestMethod]
    [DynamicData(nameof(UsageErrors))]
    public void UsageErrors_UseJsonEvenWhenParsingFailsBeforeFormatOption(string code, string[] arguments)
    {
        Failure(2, code, arguments);
    }

    [TestMethod]
    public void Json_RecognizesCommandBeforeAnOptionErrorAndOmitsUnrecognizedCommands()
    {
        var known = Failure(2, "USAGE_OPTION_UNKNOWN", "yaml", "validate", Source, "--wat");
        Assert.AreEqual("yaml validate", known.GetProperty("command").GetString());
        var unknown = Failure(2, "USAGE_FAMILY_UNKNOWN", "compile", Source);
        Assert.AreEqual(JsonValueKind.Null, unknown.GetProperty("command").ValueKind);
        var suggestion = Run("", "compile", Source);
        StringAssert.Contains(suggestion.Error, "yaml compile");
        Assert.AreEqual("", suggestion.Output);
    }

    [TestMethod]
    [DataRow("--format")]
    [DataRow("--format", "xml")]
    public void InvalidFormat_FallsBackToText(params string[] format)
    {
        var result = Run("", ["bdeck", "info", Compiled, .. format]);
        Assert.AreEqual(2, result.Code);
        Assert.AreEqual("", result.Output);
        StringAssert.Contains(result.Error, format.Length == 1 ? "USAGE_OPTION_VALUE_MISSING" : "USAGE_OPTION_VALUE_INVALID");
    }

    [TestMethod]
    public void EveryCommand_ProducesOneCommonJsonEnvelope()
    {
        var commands = new[]
        {
            new[] { "yaml", "validate", Source, "-i", Images },
            ["yaml", "compile", Source, "-i", Images, "-o", Path.Combine(_root, "new.bdeck")],
            ["bdeck", "validate", Compiled],
            ["bdeck", "decompile", Compiled, "-o", Path.Combine(_root, "out.yaml"), "-i", Path.Combine(_root, "out-images")],
            ["bdeck", "info", Compiled],
            ["legacy", "validate", Legacy],
            ["legacy", "convert", Legacy, "-o", Path.Combine(_root, "legacy.bdeck")],
            ["text", "escape", "-"],
            ["text", "code"],
            ["text", "render"],
            ["text", "render", "--tokens"],
            ["help"], ["help", "yaml"], ["help", "yaml", "compile"], ["--version"],
            ["--help"], ["yaml", "--help"], ["yaml", "compile", "--help"],
            ["yaml", "compile", Source, "-i", Images, "-o", Compiled, "-h"]
        };
        foreach (var args in commands)
        {
            var result = Run("é {{literal}}\n", [.. args, "--format", "json"]);
            Assert.AreEqual(0, result.Code, result.Error + result.Output);
            Assert.AreEqual("", result.Error);
            using var document = JsonDocument.Parse(result.Output);
            var root = document.RootElement;
            Assert.IsTrue(root.GetProperty("ok").GetBoolean());
            Assert.HasCount(0, root.GetProperty("diagnostics").EnumerateArray().ToArray());
            Assert.AreEqual(typeof(DeckTool).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion,
                root.GetProperty("tool").GetProperty("version").GetString());
        }

        var info = JsonDocument.Parse(Run("", "bdeck", "info", Compiled, "--format", "json").Output).RootElement;
        var details = info.GetProperty("result");
        Assert.AreEqual("ROOT", details.GetProperty("uid").GetString());
        Assert.AreEqual("Deck", details.GetProperty("title").GetString());
        Assert.AreEqual(1, details.GetProperty("cards").GetInt32());
        Assert.AreEqual(0, details.GetProperty("images").GetInt32());
        Assert.AreEqual(new FileInfo(Compiled).Length, details.GetProperty("sizeBytes").GetInt64());
        Assert.AreEqual(2, details.GetProperty("schemaVersion").GetInt32());
        Assert.AreEqual(1, details.GetProperty("bdeckFileVersion").GetInt32());
    }

    [TestMethod]
    public void ErrorContext_ContainsFieldPositionAndCardIdentity()
    {
        File.WriteAllText(Source, ValidYaml.Replace("question: Q", "question: '{{UNKNOWN}}'"));
        var root = Failure(1, "REFERENCE_UNKNOWN", "yaml", "validate", Source, "-i", Images);
        var diagnostic = root.GetProperty("diagnostics")[0];
        Assert.AreEqual("$.cards[0].question", diagnostic.GetProperty("path").GetString());
        Assert.AreEqual(6, diagnostic.GetProperty("line").GetInt32());
        Assert.AreEqual(15, diagnostic.GetProperty("column").GetInt32());
        Assert.AreEqual(0, diagnostic.GetProperty("card").GetProperty("index").GetInt32());
        Assert.AreEqual("Q1", diagnostic.GetProperty("card").GetProperty("uid").GetString());
    }

    [TestMethod]
    public void LegacyValidate_ChecksLanguageWithoutPublishingAnyFiles()
    {
        File.WriteAllText(Legacy, """
            {"format":"certif-buddy","schemaVersion":1,"title":"Legacy","cards":[
            {"question":"Q","answer":"A","language":"fr"},{"question":"Q","answer":"A"}]}
            """);
        var files = Directory.GetFiles(_root, "*", SearchOption.AllDirectories);
        Failure(1, "LEGACY_LANGUAGE_REQUIRED", "legacy", "validate", Legacy);
        Failure(1, "LEGACY_LANGUAGE_REQUIRED", "legacy", "convert", Legacy, "-o", Path.Combine(_root, "new.bdeck"));
        Assert.AreEqual(0, Run("", "legacy", "validate", Legacy, "--language", "fr").Code);
        CollectionAssert.AreEquivalent(files, Directory.GetFiles(_root, "*", SearchOption.AllDirectories));
        File.WriteAllText(Legacy, "{invalid");
        Failure(1, "LEGACY_JSON_INVALID", "legacy", "validate", Legacy);
    }

    [TestMethod]
    public void InvalidUtf8AndLargeSources_KeepTheirStableCodes()
    {
        File.WriteAllBytes(Source, [0xff]);
        Failure(1, "YAML_INVALID_UTF8", "yaml", "validate", Source, "-i", Images);
        foreach (var (family, path, code) in new[]
        {
            ("yaml", Source, "YAML_TOO_LARGE"), ("legacy", Legacy, "LEGACY_JSON_TOO_LARGE"), ("bdeck", Compiled, "BDECK_INVALID")
        })
        {
            using (var stream = File.Create(path))
            {
                stream.SetLength(DeckV2Parser.MaximumSourceSizeBytes + 1L);
            }
            Failure(1, code, family == "yaml" ? [family, "validate", path, "-i", Images] : [family, "validate", path]);
        }
    }

    [TestMethod]
    public void CompiledErrors_DistinguishFormatVersionAndUid()
    {
        File.WriteAllBytes(Compiled, [1, 2, 3]);
        Failure(1, "BDECK_INVALID", "bdeck", "validate", Compiled);
        WriteManifest(manifest => manifest["fileVersion"] = 999);
        Failure(1, "BDECK_VERSION_UNSUPPORTED", "bdeck", "validate", Compiled);
        WriteManifest(manifest => manifest["uid"] = "bad uid");
        Failure(1, "UID_INVALID", "bdeck", "info", Compiled);
        WriteManifest(manifest => manifest["cards"]![0]!["question"] = "");
        Failure(1, "QUESTION_EMPTY", "bdeck", "validate", Compiled);
        File.WriteAllText(Source, ValidYaml + Choice());
        WriteManifest(manifest => manifest["cards"]![0]!["elements"]![0]!["options"]!.AsArray().RemoveAt(1));
        Failure(1, "OPTION_COUNT_INVALID", "bdeck", "validate", Compiled);
        WriteManifest(manifest => manifest["cards"]![0]!["elements"]![0]!["options"]![0]!["label"] = null);
        Failure(1, "OPTION_LABEL_INVALID", "bdeck", "validate", Compiled);
        WriteManifest(manifest => manifest["cards"]![0]!["elements"]![0]!["section"] = "answer");
        Failure(1, "ELEMENT_SECTION_INVALID", "bdeck", "validate", Compiled);
    }

    [TestMethod]
    public void EnvironmentAndOutputFailures_AreDistinctFromDataAndUsage()
    {
        Failure(3, "INPUT_NOT_FOUND", "bdeck", "info", Path.Combine(_root, "missing.bdeck"));
        Failure(3, "IMAGE_DIRECTORY_NOT_FOUND", "yaml", "validate", Source, "-i", Path.Combine(_root, "missing"));
        using (var locked = new FileStream(Source, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Failure(3, "INPUT_READ_FAILED", "yaml", "validate", Source, "-i", Images);
        }
        Failure(3, "OUTPUT_EXISTS", "yaml", "compile", Source, "-i", Images, "-o", Compiled);
        Failure(2, "SOURCE_OUTPUT_CONFLICT", "yaml", "compile", Source, "-i", Images,
            "-o", Path.Combine(_root, "new.bdeck"), "--enriched-yaml", Source, "--force");
        var same = Path.Combine(_root, "same.yaml");
        Failure(2, "USAGE_PATH_COLLISION", "bdeck", "decompile", Compiled, "-o", same, "-i", same);
        using (var locked = new FileStream(Compiled, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Failure(3, "OUTPUT_WRITE_FAILED", "yaml", "compile", Source, "-i", Images, "-o", Compiled, "--force");
        }
        Failure(3, "INTERNAL_ERROR", new FailingReader(new InvalidOperationException("private detail")),
            "text", "escape");
    }

    [TestMethod]
    public void SkipValidation_ReportsWarningOnlyOnSuccessAndKeepsSafetyChecks()
    {
        var path = Path.Combine(_root, "skipped.bdeck");
        var result = Run("", "yaml", "compile", Source, "-i", Images, "-o", path, "--skip-validation", "--format", "json");
        Assert.AreEqual(0, result.Code);
        using var document = JsonDocument.Parse(result.Output);
        Assert.IsTrue(document.RootElement.GetProperty("ok").GetBoolean());
        Assert.AreEqual("ROOT", document.RootElement.GetProperty("result").GetProperty("uid").GetString());
        var warning = document.RootElement.GetProperty("diagnostics")[0];
        Assert.AreEqual("warning", warning.GetProperty("severity").GetString());
        Assert.AreEqual("VALIDATION_SKIPPED", warning.GetProperty("code").GetString());
        File.WriteAllText(Source, ValidYaml + Image("../outside.png"));
        Failure(1, "IMAGE_PATH_OUTSIDE_ROOT", "yaml", "compile", Source, "-i", Images,
            "-o", path, "--skip-validation", "--force");
    }

    [TestMethod]
    public void TextCommands_NormalizeExactlyOneTrailingNewlineAndNeverOverwriteSources()
    {
        foreach (var command in new[] { "escape", "render" })
        {
            Assert.AreEqual("été\nligne\n\n", Run("été\r\nligne\r\n\r\n", "text", command).Output);
        }
        Assert.AreEqual("`é`\n`x`\n\n", Run("é\rx\r\r", "text", "code").Output);
        var path = Path.Combine(_root, "plain.txt");
        File.WriteAllText(path, "é *x*");
        var output = Path.Combine(_root, "escaped.txt");
        Assert.AreEqual(0, Run("", "text", "escape", path, "-o", output).Code);
        CollectionAssert.AreEqual(new UTF8Encoding(false).GetBytes("é \\*x\\*\n"), File.ReadAllBytes(output));
        Failure(2, "SOURCE_OUTPUT_CONFLICT", "text", "escape", path, "-o", path.ToUpperInvariant());
        Failure(1, "TEXT_SLOT_BRACE_CONFLICT", new StringReader("{⟦a⟧"), "text", "escape");
    }

    [TestMethod]
    public void ScriptJsonStrings_ParseLikeEquivalentLiteralYamlBlocks()
    {
        var scalar = "\"é\\n\\tC:\\\\temp\\\\file \\\"quote\\\" \\u0041\"";
        File.WriteAllText(Source, ValidYaml.Replace("question: Q", "question: " + scalar));
        var scripted = new DeckV2Parser().CompileFile(Source, Images);
        File.WriteAllText(Source, ValidYaml.Replace("question: Q",
            "question: |-\n      é\n      \tC:\\temp\\file \"quote\" A"));
        var literal = new DeckV2Parser().CompileFile(Source, Images);
        Assert.AreEqual("é\n\tC:\\temp\\file \"quote\" A", scripted.Cards[0].Question);
        Assert.AreEqual(JsonSerializer.Serialize(literal), JsonSerializer.Serialize(scripted));
    }

    private JsonElement Failure(int exitCode, string code, params string[] args) =>
        Failure(exitCode, code, new StringReader(""), args);

    private static JsonElement Failure(int exitCode, string code, TextReader input, params string[] args)
    {
        var result = Run(input, [.. args, "--format", "json"]);
        Assert.AreEqual(exitCode, result.Code, result.Output + result.Error);
        Assert.AreEqual("", result.Error);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.IsFalse(root.GetProperty("ok").GetBoolean());
        Assert.AreEqual(exitCode, root.GetProperty("exitCode").GetInt32());
        Assert.AreEqual(JsonValueKind.Null, root.GetProperty("result").ValueKind);
        var diagnostics = root.GetProperty("diagnostics").EnumerateArray().ToArray();
        Assert.HasCount(1, diagnostics);
        Assert.AreEqual("error", diagnostics[0].GetProperty("severity").GetString());
        Assert.AreEqual(code, diagnostics[0].GetProperty("code").GetString(), result.Output);
        foreach (var property in new[] { "path", "line", "column", "card" })
        {
            Assert.IsTrue(diagnostics[0].TryGetProperty(property, out _), property);
        }
        return root.Clone();
    }

    private static (int Code, string Output, string Error) Run(string input, params string[] args) =>
        Run(new StringReader(input), args);

    private static (int Code, string Output, string Error) Run(TextReader input, params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = DeckTool.Run(args, output, error, input);
        return (code, output.ToString(), error.ToString());
    }

    private void WriteManifest(Action<JsonObject> change)
    {
        var bytes = BdeckSerializer.Write(new DeckV2Parser().CompileFile(Source, Images));
        using var original = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        using var reader = new StreamReader(original.GetEntry("manifest.json")!.Open());
        var manifest = JsonNode.Parse(reader.ReadToEnd())!.AsObject();
        change(manifest);
        using var stream = File.Create(Compiled);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
        using var writer = new StreamWriter(archive.CreateEntry("manifest.json").Open(), new UTF8Encoding(false));
        writer.Write(manifest.ToJsonString());
    }

    private static string Checkbox(string label) =>
        $"    elements:\n      - id: C\n        kind: checkbox\n        section: question\n        label: {label}\n";

    private static string Choice() =>
        "    elements:\n      - id: C\n        kind: radio\n        section: question\n        options:\n"
        + "          - id: A\n            label: First\n          - id: B\n            label: Second\n        expected: A\n";

    private static string Image(string asset) =>
        $"    elements:\n      - id: IMG\n        kind: image\n        section: question\n        asset: {asset}\n";

    private sealed class FailingReader(Exception exception) : TextReader
    {
        public override string ReadToEnd() => throw exception;
    }
}
