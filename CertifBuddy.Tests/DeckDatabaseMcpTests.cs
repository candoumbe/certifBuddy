using System.IO.Pipes;
using System.Reflection;
using System.Text.Json;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class DeckDatabaseMcpTests : LocalStoreTestBase
{
    [TestMethod]
    public void Drafts_AreLimitedAndCanBeDiscardedWithoutWriting()
    {
        var deck = new DeckV2("DECK", "Deck", "fr",
            [new DeckCardV2("Q1", null, "Question", "Answer", [], [])]);
        var records = ImportedPackage.FromDeckV2(deck).CreateRecords(deck.Title, Utc(2026, 11, 17, 8));
        var session = new DeckDraftSession(new LocalDatabase(DatabaseFilePath));
        var drafts = Enumerable.Range(0, 5).Select(_ => session.Create(records)).ToArray();
        var error = Assert.ThrowsExactly<McpException>(() => session.Create(records));
        StringAssert.Contains(error.Message, "DRAFT_LIMIT");
        session.Discard(drafts[0].Id);
        Assert.ThrowsExactly<McpException>(() => session.Get(drafts[0].Id));
        session.Create(records);
        Assert.IsNull(Store.GetPackage(deck.Uid));
    }

    [TestMethod]
    public void Database_MissingIsAnErrorAndIsNotCreated()
    {
        var path = Path.Combine(TestDirectory, "missing.db");
        var session = new DeckDraftSession(new LocalDatabase(path));
        var error = Assert.ThrowsExactly<McpException>(() => session.UseStore(store => store.GetPackageSummaries()));
        StringAssert.Contains(error.Message, "DATABASE_");
        Assert.IsFalse(File.Exists(path));
    }

    [TestMethod]
    public async Task Draft_RequiresConfirmationAndRejectsChangesMadeWhileUserDecides()
    {
        var initial = new DeckV2("DECK", "Deck", "fr",
            [new DeckCardV2("Q1", null, "Before", "A", [], []), new DeckCardV2("Q2", null, "Remove", "A", [], [])]);
        Store.ApplyDeckImport(ImportedPackage.FromDeckV2(initial).CreateRecords(initial.Title, Utc(2026, 11, 17, 8)));
        var changed = initial with { Cards = [initial.Cards[0] with { Question = "After" }] };
        var source = Path.Combine(TestDirectory, "proposal.bdeck");
        await File.WriteAllBytesAsync(source, BdeckSerializer.Write(changed));

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        using var serverInput = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        using var clientOutput = new AnonymousPipeClientStream(PipeDirection.Out, serverInput.ClientSafePipeHandle);
        using var serverOutput = new AnonymousPipeServerStream(PipeDirection.Out, HandleInheritability.None);
        using var clientInput = new AnonymousPipeClientStream(PipeDirection.In, serverOutput.ClientSafePipeHandle);
        var services = new ServiceCollection()
            .AddSingleton(new DeckDraftSession(new LocalDatabase(DatabaseFilePath)))
            .BuildServiceProvider();
        var tools = new McpServerPrimitiveCollection<McpServerTool>();
        foreach (var method in typeof(DeckDatabaseTools).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.GetCustomAttribute<McpServerToolAttribute>() is not null))
        {
            tools.Add(McpServerTool.Create(method, options: new McpServerToolCreateOptions { Services = services }));
        }
        await using var server = McpServer.Create(new StreamServerTransport(serverInput, serverOutput),
            new McpServerOptions { ToolCollection = tools, ProtocolVersion = "2025-11-25" }, serviceProvider: services);
        var serverTask = server.RunAsync(timeout.Token);
        var action = "decline";
        var confirmed = true;
        var editWhileConfirming = false;
        string? confirmationMessage = null;
        var options = new McpClientOptions
        {
            ProtocolVersion = "2025-11-25",
            Capabilities = new ClientCapabilities { Elicitation = new ElicitationCapability { Form = new FormElicitationCapability() } },
            Handlers = new McpClientHandlers
            {
                ElicitationHandler = (request, _) =>
                {
                    confirmationMessage = request!.Message;
                    if (editWhileConfirming)
                    {
                        Store.RenamePackage("DECK", "Concurrent");
                    }
                    return ValueTask.FromResult(new ElicitResult
                    {
                        Action = action,
                        Content = new Dictionary<string, JsonElement> { ["confirm"] = JsonSerializer.SerializeToElement(confirmed) }
                    });
                }
            }
        };
        try
        {
            await using var client = await McpClient.CreateAsync(new StreamClientTransport(clientOutput, clientInput),
                options, cancellationToken: timeout.Token);
            async Task<CallToolResult> Call(string tool, Dictionary<string, object?> args) =>
                await client.CallToolAsync(tool, args, cancellationToken: timeout.Token);
            var draft = await Call("deck_draft_import", new() { ["sourcePath"] = source });
            Assert.AreNotEqual(true, draft.IsError);
            var draftId = draft.StructuredContent!.Value.GetProperty("draftId").GetString()!;
            var summary = draft.StructuredContent.Value.GetProperty("summary");
            Assert.AreEqual(1, summary.GetProperty("modified").GetInt32());
            Assert.AreEqual(1, summary.GetProperty("archived").GetInt32());
            var detail = await Call("deck_draft_details", new() { ["draftId"] = draftId, ["cardUid"] = "Q1" });
            Assert.AreEqual("Before", detail.StructuredContent!.Value.GetProperty("before").GetProperty("question").GetString());
            Assert.AreEqual("After", detail.StructuredContent.Value.GetProperty("after").GetProperty("question").GetString());

            var declined = await Call("deck_apply_draft", new() { ["draftId"] = draftId });
            Assert.IsTrue(declined.IsError);
            StringAssert.Contains(confirmationMessage!, "1 archivée");
            Assert.AreEqual("Before", Store.GetCards("DECK")[0].Question);

            action = "accept";
            confirmed = false;
            var uncheckedConfirmation = await Call("deck_apply_draft", new() { ["draftId"] = draftId });
            Assert.IsTrue(uncheckedConfirmation.IsError);
            Assert.AreEqual("Before", Store.GetCards("DECK")[0].Question);

            confirmed = true;
            editWhileConfirming = true;
            var conflict = await Call("deck_apply_draft", new() { ["draftId"] = draftId });
            Assert.IsTrue(conflict.IsError);
            StringAssert.Contains(((TextContentBlock)conflict.Content[0]).Text, "DRAFT_CONFLICT");
            Assert.AreEqual("Before", Store.GetCards("DECK")[0].Question);
            Assert.AreEqual("Concurrent", Store.GetPackage("DECK")!.Name);

            editWhileConfirming = false;
            var fresh = await Call("deck_draft_import", new() { ["sourcePath"] = source });
            var newId = fresh.StructuredContent!.Value.GetProperty("draftId").GetString();
            var applied = await Call("deck_apply_draft", new() { ["draftId"] = newId });
            Assert.AreNotEqual(true, applied.IsError);
            Assert.AreEqual("After", Store.GetCards("DECK").Single().Question);
        }
        finally
        {
            await timeout.CancelAsync();
            try { await serverTask; }
            catch (OperationCanceledException) { }
            await services.DisposeAsync();
        }
    }
}
