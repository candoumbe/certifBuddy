using ModelContextProtocol.Client;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class DeckMcpTests
{
    [TestMethod]
    public async Task Server_DiscoversToolsAndPreservesCliResultsAndErrors()
    {
        var repository = new DirectoryInfo(AppContext.BaseDirectory);
        while (repository is not null && !File.Exists(Path.Combine(repository.FullName, "CertifBuddy.sln")))
        {
            repository = repository.Parent;
        }
        Assert.IsNotNull(repository);
        var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        var executable = Path.Combine(repository.FullName, "tools", "decks", "CertifBuddy.Decks",
            "bin", configuration, "net10.0-windows", "win-x64", "CertifBuddy.Decks.exe");
        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "CertifBuddy",
            Command = executable,
            Arguments = ["mcp"]
        });
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var client = await McpClient.CreateAsync(transport, cancellationToken: timeout.Token);

        var tools = await client.ListToolsAsync(cancellationToken: timeout.Token);
        CollectionAssert.AreEquivalent(new[]
        {
            "deck_yaml_validate", "deck_yaml_compile", "deck_bdeck_validate", "deck_bdeck_info",
            "deck_bdeck_decompile", "deck_legacy_validate", "deck_legacy_convert",
            "deck_text_escape", "deck_text_code", "deck_text_render",
            "deck_list", "deck_export", "deck_draft_import", "deck_draft_details",
            "deck_discard_draft", "deck_apply_draft"
        }, tools.Select(tool => tool.Name).ToArray());

        (string Tool, string[] Properties)[] nullableProperties =
        [
            ("deck_draft_details", ["cardUid"]),
            ("deck_list", ["search"]),
            ("deck_legacy_validate", ["language"]),
            ("deck_legacy_convert", ["language", "enrichedYamlPath", "imagesPath"]),
            ("deck_yaml_compile", ["enrichedYamlPath"])
        ];
        foreach (var (toolName, propertyNames) in nullableProperties)
        {
            var schema = tools.Single(tool => tool.Name == toolName).JsonSchema;
            var required = schema.TryGetProperty("required", out var requiredProperties)
                ? requiredProperties.EnumerateArray().Select(value => value.GetString()).ToArray()
                : [];
            foreach (var propertyName in propertyNames)
            {
                var property = schema.GetProperty("properties").GetProperty(propertyName);
                Assert.IsFalse(property.TryGetProperty("type", out _), $"{toolName}.{propertyName}");
                CollectionAssert.AreEquivalent(new[] { "string", "null" },
                    property.GetProperty("anyOf").EnumerateArray()
                        .Select(branch => branch.GetProperty("type").GetString()).ToArray());
                CollectionAssert.DoesNotContain(required, propertyName);
            }
        }
        var compileSchema = tools.Single(tool => tool.Name == "deck_yaml_compile").JsonSchema;
        Assert.AreEqual("string", compileSchema.GetProperty("properties").GetProperty("sourcePath").GetProperty("type").GetString());
        CollectionAssert.Contains(compileSchema.GetProperty("required").EnumerateArray()
            .Select(value => value.GetString()).ToArray(), "sourcePath");

        var escape = await client.CallToolAsync("deck_text_escape",
            new Dictionary<string, object?> { ["text"] = "été ⟦choix⟧ *texte*\r\n" },
            cancellationToken: timeout.Token);
        Assert.AreNotEqual(true, escape.IsError);
        Assert.AreEqual("été {{choix}} \\*texte\\*\n",
            escape.StructuredContent!.Value.GetProperty("result").GetProperty("text").GetString());

        var invalid = await client.CallToolAsync("deck_text_code",
            new Dictionary<string, object?> { ["text"] = "x", ["tabSize"] = 17 },
            cancellationToken: timeout.Token);
        Assert.IsTrue(invalid.IsError);
        Assert.AreEqual("USAGE_OPTION_VALUE_INVALID",
            invalid.StructuredContent!.Value.GetProperty("diagnostics")[0].GetProperty("code").GetString());

        var path = await client.CallToolAsync("deck_bdeck_info",
            new Dictionary<string, object?> { ["sourcePath"] = "relative.bdeck" },
            cancellationToken: timeout.Token);
        Assert.IsTrue(path.IsError);
        var networkPath = await client.CallToolAsync("deck_bdeck_info",
            new Dictionary<string, object?> { ["sourcePath"] = "//server/share/deck.bdeck" },
            cancellationToken: timeout.Token);
        Assert.IsTrue(networkPath.IsError);
        StringAssert.Contains(((ModelContextProtocol.Protocol.TextContentBlock)networkPath.Content[0]).Text,
            "Network and device paths are not supported");

        var missingText = await client.CallToolAsync("deck_text_escape",
            new Dictionary<string, object?> { ["text"] = null },
            cancellationToken: timeout.Token);
        Assert.IsTrue(missingText.IsError);

        var absentSource = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        var absentLanguage = await client.CallToolAsync("deck_legacy_validate",
            new Dictionary<string, object?> { ["sourcePath"] = absentSource }, cancellationToken: timeout.Token);
        var nullLanguage = await client.CallToolAsync("deck_legacy_validate",
            new Dictionary<string, object?> { ["sourcePath"] = absentSource, ["language"] = null }, cancellationToken: timeout.Token);
        Assert.IsTrue(absentLanguage.IsError);
        Assert.AreEqual(absentLanguage.StructuredContent!.Value.GetProperty("diagnostics")[0].GetProperty("code").GetString(),
            nullLanguage.StructuredContent!.Value.GetProperty("diagnostics")[0].GetProperty("code").GetString());

        var noConfirmation = await client.CallToolAsync("deck_apply_draft",
            new Dictionary<string, object?> { ["draftId"] = "unused" },
            cancellationToken: timeout.Token);
        Assert.IsTrue(noConfirmation.IsError);
        StringAssert.Contains(((ModelContextProtocol.Protocol.TextContentBlock)noConfirmation.Content[0]).Text,
            "CONFIRMATION_UNAVAILABLE");
    }

    [TestMethod]
    public async Task Tools_CompileAndValidateDeckWithoutOverwriting()
    {
        var root = Path.Combine(Path.GetTempPath(), "CertifBuddy MCP", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var source = Path.Combine(root, "source.yaml");
            var output = Path.Combine(root, "output.bdeck");
            await File.WriteAllTextAsync(source, """
                schemaVersion: 2
                uid: DECK
                title: Épreuve
                cards:
                  - uid: Q1
                    question: Question
                    answer: Réponse
                """);

            var compile = DeckMcpTools.YamlCompile(source, root, output);
            Assert.AreNotEqual(true, compile.IsError);
            Assert.AreEqual("DECK", compile.StructuredContent!.Value.GetProperty("result").GetProperty("uid").GetString());
            var original = await File.ReadAllBytesAsync(output);
            var duplicate = DeckMcpTools.YamlCompile(source, root, output);
            Assert.IsTrue(duplicate.IsError);
            Assert.AreEqual("OUTPUT_EXISTS", duplicate.StructuredContent!.Value.GetProperty("diagnostics")[0].GetProperty("code").GetString());
            CollectionAssert.AreEqual(original, await File.ReadAllBytesAsync(output));
            Assert.AreNotEqual(true, DeckMcpTools.BdeckValidate(output).IsError);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
