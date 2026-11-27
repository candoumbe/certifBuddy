using System.Diagnostics;
using System.Text;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Extensions.Skills;
using ModelContextProtocol.Protocol;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class DeckPublishedCliTests
{
    [TestMethod]
    [TestCategory("PublishedCli")]
    public async Task PublishedSingleFile_RunsOutsideRepositoryAndUsesUtf8WithoutBom()
    {
        var root = Path.Combine(Path.GetTempPath(), "CertifBuddy published acceptance", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var repository = new DirectoryInfo(AppContext.BaseDirectory);
            while (repository is not null && !File.Exists(Path.Combine(repository.FullName, "CertifBuddy.sln")))
            {
                repository = repository.Parent;
            }
            Assert.IsNotNull(repository);
            var project = Path.Combine(repository.FullName, "tools", "decks", "CertifBuddy.Decks", "CertifBuddy.Decks.csproj");
            var published = Path.Combine(root, "published tool");
            var publish = await Run("dotnet", root, "", "publish", project, "-c", "Release", "-r", "win-x64",
                "--self-contained", "false", "-p:PublishSingleFile=true", "-o", published);
            Assert.AreEqual(0, publish.Code, publish.Error + publish.Text);
            var exe = Path.Combine(published, "CertifBuddy.Decks.exe");
            CollectionAssert.AreEquivalent(new[] { exe }, Directory.GetFiles(published),
                string.Join(", ", Directory.GetFiles(published)));
            var version = await Run(exe, root, "", "--version", "--format", "json");
            Assert.AreEqual(0, version.Code, version.Error + version.Text);
            Assert.AreEqual("", version.Error);
            var trace = await File.ReadAllTextAsync(Path.Combine(root, "host trace.txt"));
            StringAssert.Contains(trace, "version '10.0.0'");
            StringAssert.Contains(trace, "version_compatibility_range=major");
            if (Environment.GetEnvironmentVariable("CERTIFBUDDY_TEST_DOTNET_ROOT") is { } isolatedRuntime)
            {
                StringAssert.Contains(trace, $"Chose FX version [{isolatedRuntime}\\shared\\Microsoft.NETCore.App\\");
            }
            Assert.IsFalse(version.Bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble));
            using (var json = JsonDocument.Parse(version.Bytes))
            {
                Assert.AreEqual("CertifBuddy.Decks", json.RootElement.GetProperty("tool").GetProperty("name").GetString());
                Assert.IsTrue(json.RootElement.GetProperty("ok").GetBoolean());
            }

            var images = Path.Combine(root, "image source");
            Directory.CreateDirectory(images);
            File.WriteAllBytes(Path.Combine(images, "image.png"), CardImageTestData.Png);
            var yaml = Path.Combine(root, "source deck.yaml");
            File.WriteAllText(yaml, """
                schemaVersion: 2
                title: Épreuve
                cards:
                  - uid: Q1
                    question: Q
                    answer: A
                    elements:
                      - id: IMAGE
                        kind: image
                        section: question
                        asset: image.png
                """, new UTF8Encoding(false));
            var validate = await Run(exe, root, "", "yaml", "validate", yaml, "-i", images, "--format", "json");
            Assert.AreEqual(0, validate.Code, validate.Error + validate.Text);
            Assert.AreEqual("", validate.Error);
            using (var json = JsonDocument.Parse(validate.Bytes))
            {
                Assert.IsTrue(json.RootElement.GetProperty("ok").GetBoolean());
            }

            var escape = await Run(exe, root, "été ⟦choix⟧ *texte*\r\n", "text", "escape");
            Assert.AreEqual(0, escape.Code, escape.Error);
            CollectionAssert.AreEqual(new UTF8Encoding(false).GetBytes("été {{choix}} \\*texte\\*\n"), escape.Bytes);
            var render = await Run(exe, root, "été {{choix}}\r\n", "text", "render", "--format", "json");
            Assert.AreEqual(0, render.Code, render.Error);
            using (var json = JsonDocument.Parse(render.Bytes))
            {
                Assert.AreEqual("été ⟦CHOIX⟧\n", json.RootElement.GetProperty("result").GetProperty("text").GetString());
            }
            var usage = await Run(exe, root, "", "compile", yaml, "--format", "json");
            Assert.AreEqual(2, usage.Code);
            Assert.AreEqual("", usage.Error);
            using (var json = JsonDocument.Parse(usage.Bytes))
            {
                Assert.AreEqual("USAGE_FAMILY_UNKNOWN",
                    json.RootElement.GetProperty("diagnostics")[0].GetProperty("code").GetString());
            }

            var transport = new StdioClientTransport(new StdioClientTransportOptions
            {
                Name = "CertifBuddy",
                Command = exe,
                Arguments = ["mcp"],
                WorkingDirectory = root
            });
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await using var client = await McpClient.CreateAsync(transport, cancellationToken: timeout.Token);
            var result = await client.CallToolAsync("deck_yaml_validate",
                new Dictionary<string, object?> { ["sourcePath"] = yaml, ["imagesPath"] = images },
                cancellationToken: timeout.Token);
            Assert.AreNotEqual(true, result.IsError);
            Assert.IsTrue(result.StructuredContent!.Value.GetProperty("ok").GetBoolean());
            var tools = await client.ListToolsAsync(cancellationToken: timeout.Token);
            var nullable = tools.Single(tool => tool.Name == "deck_draft_details").JsonSchema
                .GetProperty("properties").GetProperty("cardUid");
            CollectionAssert.AreEquivalent(new[] { "string", "null" }, nullable.GetProperty("anyOf")
                .EnumerateArray().Select(branch => branch.GetProperty("type").GetString()).ToArray());
#pragma warning disable MCPEXP005
            Assert.IsTrue(client.ServerCapabilities.SupportsSkills());
            var skills = await client.ListSkillsAsync(cancellationToken: timeout.Token);
            Assert.HasCount(1, skills);
            var skill = await client.GetSkillAsync(skills[0].Uri, cancellationToken: timeout.Token);
            Assert.AreEqual("skill://bdeck-authoring/SKILL.md", skill.Uri);
            var resources = skill.Resources.Entries;
            Assert.IsNotNull(resources);
            Assert.HasCount(4, resources);
            foreach (var resource in resources)
            {
                var contents = await client.ReadSkillResourceAsync(skill, resource.Uri, cancellationToken: timeout.Token);
                Assert.IsInstanceOfType<TextResourceContents>(contents.Contents.Single());
            }
            var entry = await client.ReadSkillResourceAsync(skill, skill.Uri, cancellationToken: timeout.Token);
            StringAssert.Contains(((TextResourceContents)entry.Contents.Single()).Text, "deck_draft_import");
#pragma warning restore MCPEXP005
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task<(int Code, byte[] Bytes, string Text, string Error)> Run(
        string executable, string directory, string input, params string[] args)
    {
        var start = new ProcessStartInfo
        {
            FileName = executable, WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = Encoding.ASCII, StandardOutputEncoding = Encoding.ASCII
        };
        foreach (var argument in args)
        {
            start.ArgumentList.Add(argument);
        }
        if (executable == "dotnet")
        {
            // The test host can inherit the parent build's SDK paths. The child selects its
            // own SDK from its working directory, so those paths must not mix two SDKs.
            start.Environment.Remove("MSBuildSDKsPath");
            start.Environment.Remove("MSBuildExtensionsPath");
        }
        if (executable.EndsWith("CertifBuddy.Decks.exe", StringComparison.OrdinalIgnoreCase) && args.Contains("--version"))
        {
            start.Environment["DOTNET_HOST_TRACE"] = "1";
            start.Environment["DOTNET_HOST_TRACEFILE"] = Path.Combine(directory, "host trace.txt");
        }
        if (executable.EndsWith("CertifBuddy.Decks.exe", StringComparison.OrdinalIgnoreCase)
            && Environment.GetEnvironmentVariable("CERTIFBUDDY_TEST_DOTNET_ROOT") is { } isolatedRuntime)
        {
            start.Environment["DOTNET_ROOT_X64"] = isolatedRuntime;
            start.Environment.Remove("DOTNET_ROLL_FORWARD");
        }
        using var process = Process.Start(start)!;
        using var bytes = new MemoryStream();
        var stdout = process.StandardOutput.BaseStream.CopyToAsync(bytes);
        var stderr = process.StandardError.ReadToEndAsync();
        await process.StandardInput.BaseStream.WriteAsync(new UTF8Encoding(false).GetBytes(input));
        process.StandardInput.Close();
        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(3));
        }
        catch (TimeoutException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            throw;
        }
        await stdout;
        var output = bytes.ToArray();
        return (process.ExitCode, output, new UTF8Encoding(false, true).GetString(output), await stderr);
    }
}
