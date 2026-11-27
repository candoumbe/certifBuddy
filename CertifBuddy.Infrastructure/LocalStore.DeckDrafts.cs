using System.Security.Cryptography;
using System.Text.Json;
using CertifBuddy.Core;
using Microsoft.Data.Sqlite;

namespace CertifBuddy.Infrastructure;

public sealed class DeckImportConflictException : Exception
{
    public DeckImportConflictException() : base("Le deck a changé depuis la préparation du brouillon.") { }
}

public sealed record DeckDraftChange(string Kind, string Uid, int? BeforePosition, int? AfterPosition,
    DeckCardV2? Before, DeckCardV2? After);

public sealed record DeckDraftPreview(string Revision, string Operation, string? PreviousTitle,
    string? PreviousLanguage, IReadOnlyList<DeckDraftChange> Changes);

public sealed partial class LocalStore
{
    public DeckV2 ExportDeck(string deckId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deckId);
        ValidateDeckIdentifier(deckId, nameof(deckId));
        return InConnection(connection =>
        {
            using var transaction = connection.BeginTransaction(deferred: true);
            LocalDatabase.EnsureCurrentSchemaVersion(connection);
            var package = GetPackage(connection, transaction, deckId)
                ?? throw new KeyNotFoundException("Le deck demandé est introuvable.");
            var deck = DeckContentFactory.FromRecords(package, GetCards(connection, transaction, package.Id));
            transaction.Commit();
            return deck;
        });
    }

    public DeckDraftPreview PreviewDeckDraft(PackageImportRecords records)
    {
        ArgumentNullException.ThrowIfNull(records);
        ValidateDeckImport(records);
        return InConnection(connection =>
        {
            using var transaction = connection.BeginTransaction(deferred: true);
            LocalDatabase.EnsureCurrentSchemaVersion(connection);
            var package = GetPackage(connection, transaction, records.Package.Id);
            var revision = DeckRevision(connection, transaction, records.Package.Id);
            var oldCards = package is null ? [] : GetCards(connection, transaction, package.Id);
            var previous = package is null || oldCards.Count == 0
                ? Array.Empty<DeckCardV2>()
                : DeckContentFactory.FromRecords(package, oldCards).Cards.ToArray();
            var oldByUid = previous.Select((card, index) => (card, index))
                .ToDictionary(item => item.card.Uid, StringComparer.OrdinalIgnoreCase);
            var archived = package is null ? [] : GetCards(connection, transaction, package.Id, active: false);
            var archivedByUid = archived.ToDictionary(card => card.Uid, StringComparer.OrdinalIgnoreCase);

            var changes = new List<DeckDraftChange>();
            var incoming = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var card in records.Cards.OrderBy(card => card.Position))
            {
                var content = card.DeckContent!;
                incoming.Add(content.Uid);
                if (!oldByUid.TryGetValue(content.Uid, out var old))
                {
                    var existed = archivedByUid.TryGetValue(content.Uid, out var oldArchived);
                    var oldContent = oldArchived is null ? null : oldArchived.DeckContent
                        ?? DeckContentFactory.FromPlainCard(new ImportedCard(oldArchived.Question, oldArchived.Answer,
                            oldArchived.Explanation, oldArchived.Language, oldArchived.Tags)
                        {
                            Type = oldArchived.Type, Choices = oldArchived.Choices,
                            ImageData = oldArchived.ImageData, AnswerImageData = oldArchived.AnswerImageData
                        }, oldArchived.Uid);
                    changes.Add(new(existed ? "reactivated" : "added", content.Uid,
                        null, card.Position, oldContent, content));
                }
                else if (JsonSerializer.Serialize(old.card) != JsonSerializer.Serialize(content) || old.index != card.Position)
                {
                    changes.Add(new("modified", content.Uid, old.index, card.Position, old.card, content));
                }
            }
            foreach (var (card, index) in previous.Select((card, index) => (card, index)))
            {
                if (!incoming.Contains(card.Uid))
                {
                    changes.Add(new("archived", card.Uid, index, null, card, null));
                }
            }

            transaction.Commit();
            return new DeckDraftPreview(revision, package is null ? "create" : "update",
                package?.Name, package?.Language, changes);
        });
    }

    private static string DeckRevision(SqliteConnection connection, SqliteTransaction transaction, string deckId)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        string[] queries =
        [
            "SELECT id, name, language, created_at, updated_at FROM packages WHERE id = $id;",
            """
            SELECT id, uid, position, question, answer, explanation, language, type, image_data,
                   answer_image_data, deck_content, is_active
            FROM cards WHERE package_id = $id ORDER BY id;
            """,
            """
            SELECT tags.card_id, tags.position, tags.tag FROM card_tags AS tags
            JOIN cards ON cards.id = tags.card_id WHERE cards.package_id = $id ORDER BY tags.card_id, tags.position;
            """,
            """
            SELECT choices.card_id, choices.position, choices.text, choices.is_correct FROM card_choices AS choices
            JOIN cards ON cards.id = choices.card_id WHERE cards.package_id = $id ORDER BY choices.card_id, choices.position;
            """
        ];
        foreach (var query in queries)
        {
            hash.AppendData([0]);
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = query;
            command.Parameters.AddWithValue("$id", deckId);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var row = new object?[reader.FieldCount];
                for (var index = 0; index < row.Length; index++)
                {
                    row[index] = reader.IsDBNull(index) ? null : reader.GetValue(index);
                }
                var bytes = JsonSerializer.SerializeToUtf8Bytes(row);
                hash.AppendData(BitConverter.GetBytes(bytes.Length));
                hash.AppendData(bytes);
            }
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }
}
