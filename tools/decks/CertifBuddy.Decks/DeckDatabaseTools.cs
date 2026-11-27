using System.ComponentModel;
using System.Security.Cryptography;
using System.Text.Json;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace CertifBuddy.Decks;

internal sealed record DeckDraft(string Id, PackageImportRecords Records, DeckDraftPreview Preview, DateTimeOffset ExpiresAt)
{
    public bool Applying { get; set; }
}

internal sealed class DeckDraftSession
{
    private readonly Dictionary<string, DeckDraft> _drafts = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();
    private readonly LocalDatabase _database;
    private readonly LocalStore _store;

    public DeckDraftSession() : this(new LocalDatabase()) { }

    internal DeckDraftSession(LocalDatabase database)
    {
        _database = database;
        _store = new LocalStore(database);
    }

    public T UseStore<T>(Func<LocalStore, T> operation)
    {
        try
        {
            _database.ValidateExisting();
            return operation(_store);
        }
        catch (LocalStorageException exception)
        {
            throw new McpException($"DATABASE_{exception.Kind}: {exception.Message}");
        }
    }

    public DeckDraft Create(PackageImportRecords records)
    {
        var preview = UseStore(store => store.PreviewDeckDraft(records));
        lock (_lock)
        {
            RemoveExpired();
            if (_drafts.Count >= 5)
            {
                throw new McpException("DRAFT_LIMIT: discard an existing draft before creating another.");
            }
            var draft = new DeckDraft(Guid.NewGuid().ToString("N"), records, preview, DateTimeOffset.UtcNow.AddMinutes(30));
            _drafts.Add(draft.Id, draft);
            return draft;
        }
    }

    public DeckDraft Get(string id)
    {
        lock (_lock)
        {
            RemoveExpired();
            return _drafts.TryGetValue(id, out var draft)
                ? draft : throw new McpException("DRAFT_NOT_FOUND: the draft is missing or expired; prepare it again.");
        }
    }

    public DeckDraft BeginApply(string id)
    {
        lock (_lock)
        {
            var draft = Get(id);
            if (draft.Applying)
            {
                throw new McpException("DRAFT_IN_USE: this draft is already awaiting confirmation.");
            }
            draft.Applying = true;
            return draft;
        }
    }

    public void EndApply(DeckDraft draft, bool applied)
    {
        lock (_lock)
        {
            if (applied)
            {
                _drafts.Remove(draft.Id);
            }
            else
            {
                draft.Applying = false;
                RemoveExpired();
            }
        }
    }

    public void Discard(string id)
    {
        lock (_lock)
        {
            var draft = Get(id);
            if (draft.Applying)
            {
                throw new McpException("DRAFT_IN_USE: this draft is awaiting confirmation.");
            }
            _drafts.Remove(id);
        }
    }

    private void RemoveExpired()
    {
        foreach (var draft in _drafts.Values.Where(draft => !draft.Applying && draft.ExpiresAt <= DateTimeOffset.UtcNow).ToArray())
        {
            _drafts.Remove(draft.Id);
        }
    }
}

[McpServerToolType]
internal sealed class DeckDatabaseTools
{
    [McpServerTool(Name = "deck_list", ReadOnly = true, OpenWorld = false), Description("List decks in the current user's local Certif Buddy database.")]
    public static CallToolResult List(DeckDraftSession session,
        [Description("Case-insensitive title filter.")] string? search = null,
        [Description("Zero-based offset.")] int offset = 0,
        [Description("Page size from 1 to 100.")] int limit = 20)
    {
        ValidatePage(offset, limit);
        var all = session.UseStore(store => store.GetPackageSummaries())
            .Where(item => search is null || item.Package.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        return Result(new
        {
            total = all.Length,
            items = all.Skip(offset).Take(limit).Select(item => new
            {
                uid = item.Package.Id, title = item.Package.Name, language = item.Package.Language, cards = item.CardCount
            }),
            nextOffset = offset < all.Length && limit < all.Length - offset ? (int?)(offset + limit) : null
        });
    }

    [McpServerTool(Name = "deck_export", Destructive = true, OpenWorld = false), Description("Export a local deck to a .bdeck file, retaining deck and card UIDs. It excludes review progress.")]
    public static CallToolResult Export(DeckDraftSession session,
        [Description("UID of the local deck.")] string deckUid,
        [Description("Absolute output path ending in .bdeck.")] string outputPath,
        [Description("Allow replacing an existing file.")] bool force = false)
    {
        outputPath = DeckMcpTools.PathArgument(outputPath);
        if (!string.Equals(Path.GetExtension(outputPath), ".bdeck", StringComparison.OrdinalIgnoreCase))
        {
            throw new McpException("OUTPUT_EXTENSION_INVALID: outputPath must end in .bdeck.");
        }
        DeckV2 deck;
        try
        {
            deck = session.UseStore(store => store.ExportDeck(deckUid));
        }
        catch (KeyNotFoundException)
        {
            throw new McpException("DECK_NOT_FOUND: no local deck has this UID.");
        }
        var diagnostics = new List<DeckDiagnostic>();
        try
        {
            OutputPublication.Write(new Dictionary<string, byte[]> { [Path.GetFullPath(outputPath)] = BdeckSerializer.Write(deck) },
                force, diagnostics.Add);
        }
        catch (Exception exception) when (DeckDiagnostics.Get(exception) is not null)
        {
            var diagnostic = DeckDiagnostics.Get(exception)!;
            throw new McpException($"{diagnostic.Code}: {diagnostic.Message}");
        }
        return Result(new { uid = deck.Uid, path = Path.GetFullPath(outputPath), cards = deck.Cards.Count, diagnostics });
    }

    [McpServerTool(Name = "deck_draft_import", ReadOnly = true, OpenWorld = false), Description("Validate a complete .bdeck and prepare an in-memory draft. Cards missing from an existing deck will be archived. This does not write to the database.")]
    public static CallToolResult Draft(DeckDraftSession session,
        [Description("Absolute path to the complete .bdeck proposal.")] string sourcePath)
    {
        sourcePath = DeckMcpTools.PathArgument(sourcePath);
        ImportedPackage package;
        try
        {
            LocalFilePaths.RejectLinks(sourcePath);
            package = new PackageImportFileReader().Read(sourcePath);
        }
        catch (PackageImportException exception)
        {
            throw new McpException($"DECK_INVALID: {exception.Message}");
        }
        catch (InvalidDataException exception)
        {
            throw new McpException($"INPUT_UNSAFE: {exception.Message}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new McpException($"INPUT_UNREADABLE: {exception.Message}");
        }
        var records = package.CreateRecords(package.Title, DateTimeOffset.UtcNow);
        return Result(Summary(session.Create(records)));
    }

    [McpServerTool(Name = "deck_draft_details", ReadOnly = true, OpenWorld = false), Description("List draft changes, or provide a card UID to inspect its complete before/after content. Images are represented by metadata and SHA-256, not image bytes.")]
    public static CallToolResult Details(DeckDraftSession session,
        [Description("Draft identifier returned by deck_draft_import.")] string draftId,
        [Description("Optional card UID to inspect before and after.")] string? cardUid = null,
        [Description("Zero-based offset for the change list.")] int offset = 0,
        [Description("Page size from 1 to 100 for the change list.")] int limit = 20)
    {
        ValidatePage(offset, limit);
        var draft = session.Get(draftId);
        if (cardUid is not null)
        {
            var change = draft.Preview.Changes.FirstOrDefault(item =>
                string.Equals(item.Uid, cardUid, StringComparison.OrdinalIgnoreCase))
                ?? throw new McpException("DRAFT_CARD_NOT_FOUND: this card has no changes in the draft.");
            return Result(new { change.Kind, change.Uid, change.BeforePosition, change.AfterPosition,
                before = CardDetails(change.Before), after = CardDetails(change.After) });
        }
        var changes = draft.Preview.Changes;
        return Result(new
        {
            total = changes.Count,
            items = changes.Skip(offset).Take(limit).Select(change => new
            {
                change.Kind, change.Uid, change.BeforePosition, change.AfterPosition
            }),
            nextOffset = offset < changes.Count && limit < changes.Count - offset ? (int?)(offset + limit) : null
        });
    }

    [McpServerTool(Name = "deck_discard_draft", Destructive = false, OpenWorld = false), Description("Discard an in-memory draft without modifying the database.")]
    public static CallToolResult Discard(DeckDraftSession session, [Description("Draft identifier.")] string draftId)
    {
        session.Discard(draftId);
        return Result(new { discarded = draftId });
    }

    [McpServerTool(Name = "deck_apply_draft", Destructive = true, OpenWorld = false), Description("Ask the user to confirm the draft summary, then atomically apply it only if the local deck has not changed.")]
    public static async Task<CallToolResult> Apply(DeckDraftSession session, McpServer server,
        [Description("Draft identifier.")] string draftId, CancellationToken cancellationToken)
    {
        if (server.ClientCapabilities?.Elicitation?.Form is null)
        {
            throw new McpException("CONFIRMATION_UNAVAILABLE: this client does not support form elicitation; no changes were applied.");
        }
        var draft = session.BeginApply(draftId);
        var applied = false;
        try
        {
            var changes = draft.Preview.Changes;
            var message = $"Deck « {draft.Records.Package.Name} » ({draft.Records.Package.Id}) : "
                + $"{changes.Count(c => c.Kind == "added")} ajoutée(s), "
                + $"{changes.Count(c => c.Kind == "modified")} modifiée(s), "
                + $"{changes.Count(c => c.Kind == "archived")} archivée(s), "
                + $"{changes.Count(c => c.Kind == "reactivated")} réactivée(s). "
                + $"Titre précédent : {draft.Preview.PreviousTitle ?? "(nouveau)"}, "
                + $"langue précédente : {draft.Preview.PreviousLanguage ?? "(aucune)"}, "
                + $"nouvelle langue : {draft.Records.Package.Language ?? "(aucune)"}. "
                + "Si l'application est ouverte, ses écrans ou éditeurs peuvent conserver un ancien état.";
            var response = await server.ElicitAsync(new ElicitRequestParams
            {
                Message = message,
                RequestedSchema = new ElicitRequestParams.RequestSchema
                {
                    Properties = new Dictionary<string, ElicitRequestParams.PrimitiveSchemaDefinition>
                    {
                        ["confirm"] = new ElicitRequestParams.BooleanSchema
                        {
                            Title = "Appliquer ces modifications",
                            Default = false
                        }
                    },
                    Required = ["confirm"]
                }
            }, cancellationToken);
            if (response.Action != "accept" || response.Content is null
                || !response.Content.TryGetValue("confirm", out var confirmed) || confirmed.ValueKind != JsonValueKind.True)
            {
                throw new McpException("CONFIRMATION_DECLINED: no changes were applied.");
            }
            if (draft.ExpiresAt <= DateTimeOffset.UtcNow)
            {
                throw new McpException("DRAFT_EXPIRED: prepare a new draft; no changes were applied.");
            }
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                session.UseStore(store => store.ApplyDeckImport(draft.Records, draft.Preview.Revision));
            }
            catch (DeckImportConflictException)
            {
                throw new McpException("DRAFT_CONFLICT: the deck changed since the preview; prepare a new draft.");
            }
            applied = true;
            return Result(new { applied = true, summary = Summary(draft) });
        }
        finally
        {
            session.EndApply(draft, applied);
        }
    }

    private static object Summary(DeckDraft draft) => new
    {
        draftId = draft.Id,
        operation = draft.Preview.Operation,
        deck = new { uid = draft.Records.Package.Id, title = draft.Records.Package.Name, language = draft.Records.Package.Language },
        previous = new { title = draft.Preview.PreviousTitle, language = draft.Preview.PreviousLanguage },
        summary = new
        {
            added = draft.Preview.Changes.Count(change => change.Kind == "added"),
            modified = draft.Preview.Changes.Count(change => change.Kind == "modified"),
            archived = draft.Preview.Changes.Count(change => change.Kind == "archived"),
            reactivated = draft.Preview.Changes.Count(change => change.Kind == "reactivated")
        },
        expiresAt = draft.ExpiresAt
    };

    private static object? CardDetails(DeckCardV2? card) => card is null ? null : new
    {
        card.Uid, card.Instructions, card.Question, card.Answer, card.Tags,
        elements = card.Elements.Select(ElementDetails)
    };

    private static object ElementDetails(DeckElementV2 element) => element switch
    {
        DeckImageV2 image => new { kind = "image", image.Id, image.Section, image.AssetName, image.Alt,
            sizeBytes = image.ImageData.Length, sha256 = Convert.ToHexString(SHA256.HashData(image.ImageData)) },
        DeckCheckboxV2 checkbox => new { kind = "checkbox", checkbox.Id, checkbox.Section, checkbox.Label, checkbox.Expected },
        DeckChoiceControlV2 choice => new { kind = choice.Kind.ToString(), choice.Id, choice.Section, choice.Label,
            choice.Options, choice.Expected, choice.Layout },
        _ => throw new InvalidDataException("Type d'élément du deck inconnu.")
    };

    private static void ValidatePage(int offset, int limit)
    {
        if (offset < 0 || limit is < 1 or > 100)
        {
            throw new McpException("PAGE_INVALID: offset must be non-negative and limit must be between 1 and 100.");
        }
    }

    private static CallToolResult Result(object value)
    {
        var json = JsonSerializer.SerializeToElement(value, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        return new CallToolResult { StructuredContent = json, Content = [new TextContentBlock { Text = json.GetRawText() }] };
    }
}
