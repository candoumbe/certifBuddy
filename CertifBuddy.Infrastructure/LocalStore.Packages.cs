using System.Text.Json;
using CertifBuddy.Core;
using Microsoft.Data.Sqlite;

namespace CertifBuddy.Infrastructure;

public sealed partial class LocalStore
{
    public void CreatePackage(
        PackageRecord package,
        IReadOnlyCollection<CardRecord> cards,
        DateTimeOffset importedAt,
        string? librarySource = null)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(cards);
        if (librarySource is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(librarySource);
        }

        var records = new PackageImportRecords(package, cards.ToArray(), importedAt);
        ValidatePackage(package, records.Cards, nameof(package), nameof(cards));
        CreatePackagesCore([records], librarySource);
    }

    public void CreatePackages(IReadOnlyCollection<PackageImportRecords> packages)
    {
        ArgumentNullException.ThrowIfNull(packages);
        if (packages.Count == 0)
        {
            throw new ArgumentException("Au moins un paquet est requis.", nameof(packages));
        }

        foreach (var records in packages)
        {
            ArgumentNullException.ThrowIfNull(records);
            ArgumentNullException.ThrowIfNull(records.Package);
            ArgumentNullException.ThrowIfNull(records.Cards);
            ValidatePackage(records.Package, records.Cards, nameof(packages), nameof(packages));
        }

        CreatePackagesCore(packages);
    }

    public DeckImportChangeSummary PreviewDeckImport(PackageImportRecords records)
    {
        ArgumentNullException.ThrowIfNull(records);
        ValidateDeckImport(records);
        return InConnection(connection => CalculateDeckImportChanges(connection, records));
    }

    public DeckImportChangeSummary ApplyDeckImport(PackageImportRecords records, string? expectedRevision = null)
    {
        ArgumentNullException.ThrowIfNull(records);
        ValidateDeckImport(records);
        return InConnection(connection =>
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                if (expectedRevision is not null)
                {
                    LocalDatabase.EnsureCurrentSchemaVersion(connection);
                    if (!string.Equals(expectedRevision, DeckRevision(connection, transaction, records.Package.Id), StringComparison.Ordinal))
                    {
                        throw new DeckImportConflictException();
                    }
                }
                var changes = CalculateDeckImportChanges(connection, transaction, records);
                bool packageExists;
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = "SELECT EXISTS (SELECT 1 FROM packages WHERE id = $id);";
                    command.Parameters.AddWithValue("$id", records.Package.Id);
                    packageExists = Convert.ToInt32(command.ExecuteScalar()) == 1;
                }
                if (!packageExists)
                {
                    InsertPackage(connection, transaction, records, librarySource: null);
                }
                else
                {
                    Execute(connection, transaction, """
                        UPDATE packages
                        SET name = $name, language = $language, updated_at = $updated_at
                        WHERE id = $id;
                        """,
                        ("$name", records.Package.Name),
                        ("$language", records.Package.Language),
                        ("$updated_at", FormatDate(records.ImportedAt)),
                        ("$id", records.Package.Id));
                    Execute(connection, transaction, """
                        UPDATE cards SET is_active = 0
                        WHERE package_id = $package_id;
                        """,
                        ("$package_id", records.Package.Id));
                    MoveDeckCardsToTemporaryPositions(connection, transaction, records.Package.Id,
                        records.Cards.Max(card => (long)card.Position));

                    foreach (var card in records.Cards.OrderBy(card => card.Position))
                    {
                        var existingId = FindCardIdByUid(
                            connection,
                            transaction,
                            records.Package.Id,
                            card.Uid);
                        if (existingId is null)
                        {
                            InsertDeckCard(connection, transaction, records, card);
                            continue;
                        }

                        UpdateDeckCard(connection, transaction, existingId, card);
                    }

                    CompactArchivedDeckCardPositions(
                        connection,
                        transaction,
                        records.Package.Id,
                        records.Cards.Max(card => (long)card.Position) + 1);
                }

                transaction.Commit();
                return changes;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    private static void ValidateDeckImport(PackageImportRecords records)
    {
        ArgumentNullException.ThrowIfNull(records.Package);
        ArgumentNullException.ThrowIfNull(records.Cards);
        if (records.Cards.Any(card => card?.DeckContent is null))
        {
            throw new ArgumentException("Un import v2 doit contenir uniquement des cartes v2.", nameof(records));
        }

        ValidatePackage(records.Package, records.Cards, nameof(records), nameof(records));
    }

    private DeckImportChangeSummary CalculateDeckImportChanges(
        SqliteConnection connection,
        PackageImportRecords records) =>
        CalculateDeckImportChanges(connection, transaction: null, records);

    private static DeckImportChangeSummary CalculateDeckImportChanges(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        PackageImportRecords records)
    {
        var existing = new Dictionary<string, (string? Content, bool IsActive)>(StringComparer.OrdinalIgnoreCase);
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                SELECT uid, deck_content, is_active
                FROM cards
                WHERE package_id = $package_id;
                """;
            command.Parameters.AddWithValue("$package_id", records.Package.Id);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                existing.Add(
                    reader.GetString(0),
                    (SerializeDeckContent(DeserializeDeckContent(reader.IsDBNull(1) ? null : reader.GetString(1))),
                        reader.GetInt64(2) == 1));
            }
        }

        var added = 0;
        var modified = 0;
        var incoming = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var card in records.Cards)
        {
            incoming.Add(card.Uid);
            var content = SerializeDeckContent(card.DeckContent);
            if (!existing.TryGetValue(card.Uid, out var stored) || !stored.IsActive)
            {
                added++;
            }
            else if (!string.Equals(stored.Content, content, StringComparison.Ordinal))
            {
                modified++;
            }
        }

        var removed = existing.Count(pair => pair.Value.IsActive && !incoming.Contains(pair.Key));
        return new DeckImportChangeSummary(added, modified, removed);
    }

    private static string? FindCardIdByUid(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string packageId,
        string uid)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT id FROM cards
            WHERE package_id = $package_id AND uid = $uid;
            """;
        command.Parameters.AddWithValue("$package_id", packageId);
        command.Parameters.AddWithValue("$uid", uid);
        var result = command.ExecuteScalar();
        return result is null or DBNull ? null : Convert.ToString(result);
    }

    private static void MoveDeckCardsToTemporaryPositions(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string packageId,
        long lastIncomingPosition)
    {
        var cards = new List<string>();
        long highestPosition = -1;
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                SELECT id, position
                FROM cards
                WHERE package_id = $package_id
                ORDER BY position;
                """;
            command.Parameters.AddWithValue("$package_id", packageId);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                cards.Add(reader.GetString(0));
                highestPosition = Math.Max(highestPosition, reader.GetInt64(1));
            }
        }

        highestPosition = Math.Max(highestPosition, lastIncomingPosition);
        if (highestPosition > long.MaxValue - cards.Count)
        {
            throw new InvalidOperationException("Les positions des cartes du deck ne peuvent plus être déplacées.");
        }

        var temporaryPosition = highestPosition + 1;
        foreach (var cardId in cards)
        {
            Execute(connection, transaction, """
                UPDATE cards SET position = $position WHERE id = $id;
                """,
                ("$position", temporaryPosition++),
                ("$id", cardId));
        }
    }

    private static void CompactArchivedDeckCardPositions(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string packageId,
        long firstArchivedPosition)
    {
        var archivedIds = new List<string>();
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                SELECT id
                FROM cards
                WHERE package_id = $package_id AND is_active = 0
                ORDER BY position;
                """;
            command.Parameters.AddWithValue("$package_id", packageId);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                archivedIds.Add(reader.GetString(0));
            }
        }

        var position = firstArchivedPosition;
        foreach (var cardId in archivedIds)
        {
            Execute(connection, transaction, """
                UPDATE cards SET position = $position WHERE id = $id;
                """,
                ("$position", position++),
                ("$id", cardId));
        }
    }

    private static void InsertDeckCard(
        SqliteConnection connection,
        SqliteTransaction transaction,
        PackageImportRecords records,
        CardRecord card)
    {
        Execute(connection, transaction, """
            INSERT INTO cards (
                id, uid, package_id, position, question, answer, explanation, language,
                created_at, type, image_data, answer_image_data, deck_content, is_active
            ) VALUES (
                $id, $uid, $package_id, $position, $question, $answer, $explanation, $language,
                $created_at, 'card', NULL, NULL, $deck_content, 1
            );
            """,
            ("$id", card.Id),
            ("$uid", card.Uid),
            ("$package_id", card.PackageId),
            ("$position", card.Position),
            ("$question", card.Question),
            ("$answer", card.Answer),
            ("$explanation", card.Explanation),
            ("$language", card.Language),
            ("$created_at", FormatDate(records.ImportedAt)),
            ("$deck_content", SerializeDeckContent(card.DeckContent)));
        Execute(connection, transaction, """
            INSERT INTO card_review_state (card_id, level, due_at, last_reviewed_at)
            VALUES ($card_id, 0, $due_at, NULL);
            """,
            ("$card_id", card.Id),
            ("$due_at", FormatDate(records.ImportedAt)));
        InsertCardTags(connection, transaction, card.Id, card.Tags);
    }

    private static void UpdateDeckCard(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string existingId,
        CardRecord card)
    {
        Execute(connection, transaction, """
            UPDATE cards
            SET position = $position,
                question = $question,
                answer = $answer,
                explanation = $explanation,
                language = $language,
                deck_content = $deck_content,
                is_active = 1
            WHERE id = $id;
            """,
            ("$position", card.Position),
            ("$question", card.Question),
            ("$answer", card.Answer),
            ("$explanation", card.Explanation),
            ("$language", card.Language),
            ("$deck_content", SerializeDeckContent(card.DeckContent)),
            ("$id", existingId));
        Execute(connection, transaction, "DELETE FROM card_tags WHERE card_id = $card_id;",
            ("$card_id", existingId));
        Execute(connection, transaction, "DELETE FROM card_choices WHERE card_id = $card_id;",
            ("$card_id", existingId));
        InsertCardTags(connection, transaction, existingId, card.Tags);
    }

    private static void ValidatePackage(
        PackageRecord package,
        IReadOnlyCollection<CardRecord> cards,
        string packageParameterName,
        string cardsParameterName)
    {
        ValidateDeckIdentifier(package.Id, packageParameterName);
        if (cards.Count is < 1 or > MaximumCardsPerPackage)
        {
            throw new ArgumentOutOfRangeException(
                cardsParameterName,
                $"Un paquet doit contenir entre 1 et {MaximumCardsPerPackage} cartes.");
        }

        var richCards = cards.Where(card => card.DeckContent is not null).ToArray();
        if (richCards.Length > 0)
        {
            if (richCards.Length != cards.Count)
            {
                throw new ArgumentException(
                    "Un deck ne peut pas mélanger le format de carte v2 et les cartes legacy.",
                    cardsParameterName);
            }

            var orderedCards = cards.OrderBy(card => card.Position).ToArray();
            var deck = new DeckV2(
                package.Id,
                package.Name,
                package.Language,
                orderedCards.Select(card => card.DeckContent!).ToArray());
            DeckV2Validator.Validate(deck);
            if (orderedCards.Where(card =>
                    !string.Equals(card.Uid, card.DeckContent!.Uid, StringComparison.OrdinalIgnoreCase))
                .Any())
            {
                throw new ArgumentException("Les identifiants locaux doivent correspondre aux UID du deck.", cardsParameterName);
            }
        }

        foreach (var card in cards)
        {
            ArgumentNullException.ThrowIfNull(card);
            ValidateUuidV4(card.Id, cardsParameterName);
            ValidateDeckIdentifier(card.Uid, cardsParameterName);
            if (!string.Equals(card.PackageId, package.Id, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    "Toutes les cartes doivent appartenir au paquet créé.",
                    cardsParameterName);
            }

            ArgumentNullException.ThrowIfNull(card.Tags);
            if (card.DeckContent is null
                && string.IsNullOrWhiteSpace(card.Question)
                && card.ImageData is null)
            {
                throw new ArgumentException(
                    "A card requires question text or an image.",
                    cardsParameterName);
            }

            if (card.ImageData is not null
                && CardImageValidator.GetValidationError(card.ImageData) is not null)
            {
                throw new ArgumentException("The card image is invalid.", cardsParameterName);
            }

            if (card.AnswerImageData is not null
                && CardImageValidator.GetValidationError(card.AnswerImageData) is not null)
            {
                throw new ArgumentException("The answer image is invalid.", cardsParameterName);
            }
        }
    }

    private void CreatePackagesCore(
        IReadOnlyCollection<PackageImportRecords> packages,
        string? librarySource = null)
    {
        InConnection(connection =>
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                foreach (var records in packages)
                {
                    InsertPackage(connection, transaction, records, librarySource);
                }

                transaction.Commit();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }

            return true;
        });
    }

    private static void InsertPackage(
        SqliteConnection connection,
        SqliteTransaction transaction,
        PackageImportRecords records,
        string? librarySource)
    {
        var package = records.Package;
        Execute(connection, transaction, """
            INSERT INTO packages (id, name, created_at, updated_at, library_source, language)
            VALUES ($id, $name, $created_at, $updated_at, $library_source, $language);
            """,
            ("$id", package.Id),
            ("$name", package.Name),
            ("$created_at", FormatDate(package.CreatedAt)),
            ("$updated_at", FormatDate(package.UpdatedAt)),
            ("$library_source", librarySource),
            ("$language", package.Language));

        foreach (var card in records.Cards)
        {
            Execute(connection, transaction, """
                INSERT INTO cards (
                    id, uid, package_id, position, question, answer,
                    explanation, language, created_at, type, image_data, answer_image_data,
                    deck_content, is_active
                ) VALUES (
                    $id, $uid, $package_id, $position, $question, $answer,
                    $explanation, $language, $created_at, $type, $image_data, $answer_image_data,
                    $deck_content, 1
                );
                """,
                ("$id", card.Id),
                ("$uid", card.Uid),
                ("$package_id", card.PackageId),
                ("$position", card.Position),
                ("$question", card.Question),
                ("$answer", card.Answer),
                ("$explanation", card.Explanation),
                ("$language", card.Language),
                ("$created_at", FormatDate(card.CreatedAt)),
                ("$type", FormatCardType(card.Type)),
                ("$image_data", card.ImageData),
                ("$answer_image_data", card.AnswerImageData),
                ("$deck_content", SerializeDeckContent(card.DeckContent)));
            InsertCardChoices(connection, transaction, card.Id, card.Choices);

            Execute(connection, transaction, """
                INSERT INTO card_review_state (card_id, level, due_at, last_reviewed_at)
                VALUES ($card_id, 0, $due_at, NULL);
                """,
                ("$card_id", card.Id),
                ("$due_at", FormatDate(records.ImportedAt)));

            for (var position = 0; position < card.Tags.Count; position++)
            {
                Execute(connection, transaction, """
                    INSERT INTO card_tags (card_id, tag, position)
                    VALUES ($card_id, $tag, $position);
                    """,
                    ("$card_id", card.Id),
                    ("$tag", card.Tags[position]),
                    ("$position", position));
            }
        }
    }

    public IReadOnlyList<PackageRecord> GetPackages()
    {
        return InConnection(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT id, name, created_at, updated_at, language
                FROM packages
                ORDER BY created_at, id;
                """;
            using var reader = command.ExecuteReader();
            var packages = new List<PackageRecord>();
            while (reader.Read())
            {
                packages.Add(new PackageRecord(
                    reader.GetString(0),
                    reader.GetString(1),
                    ParseDate(reader.GetString(2)),
                    ParseDate(reader.GetString(3)))
                {
                    Language = reader.IsDBNull(4) ? null : reader.GetString(4)
                });
            }

            return packages
                .OrderBy(package => package.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(package => package.Id, StringComparer.Ordinal)
                .ToArray();
        });
    }

    public IReadOnlyList<PackageSummary> GetPackageSummaries()
    {
        return InConnection(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT packages.id, packages.name, packages.created_at, packages.updated_at,
                       SUM(CASE WHEN cards.is_active = 1 THEN 1 ELSE 0 END),
                       packages.language
                FROM packages
                LEFT JOIN cards ON cards.package_id = packages.id
                GROUP BY packages.id, packages.name, packages.created_at, packages.updated_at,
                         packages.language
                ORDER BY packages.created_at, packages.id;
                """;
            using var reader = command.ExecuteReader();
            var summaries = new List<PackageSummary>();
            while (reader.Read())
            {
                var package = new PackageRecord(
                        reader.GetString(0),
                        reader.GetString(1),
                        ParseDate(reader.GetString(2)),
                        ParseDate(reader.GetString(3)))
                {
                    Language = reader.IsDBNull(5) ? null : reader.GetString(5)
                };
                summaries.Add(new PackageSummary(package, reader.GetInt32(4)));
            }

            return summaries
                .OrderBy(summary => summary.Package.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(summary => summary.Package.Id, StringComparer.Ordinal)
                .ToArray();
        });
    }

    public PackageRecord? GetPackage(string packageId)
    {
        return InConnection(connection => GetPackage(connection, null, packageId));
    }

    private static PackageRecord? GetPackage(SqliteConnection connection, SqliteTransaction? transaction, string packageId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
                SELECT id, name, created_at, updated_at, language
                FROM packages
                WHERE id = $id;
                """;
        command.Parameters.AddWithValue("$id", packageId);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new PackageRecord(
                reader.GetString(0),
                reader.GetString(1),
                ParseDate(reader.GetString(2)),
                ParseDate(reader.GetString(3)))
            {
                Language = reader.IsDBNull(4) ? null : reader.GetString(4)
            }
            : null;
    }

    public bool RenamePackage(string packageId, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        ArgumentNullException.ThrowIfNull(name);
        var normalizedName = name.Trim();
        var characterCount = normalizedName.EnumerateRunes().Count();
        if (characterCount is < 1 or > 100)
        {
            throw new ArgumentException(
                "Le nom du paquet doit contenir entre 1 et 100 caractères après suppression des espaces superflus.",
                nameof(name));
        }

        return InConnection(connection =>
            Execute(
                connection,
                null,
                """
                UPDATE packages
                SET name = $name, updated_at = $updated_at
                WHERE id = $id;
                """,
                ("$name", normalizedName),
                ("$updated_at", FormatDate(DateTimeOffset.UtcNow)),
                ("$id", packageId)) > 0);
    }

    public bool DeletePackage(string packageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        return InConnection(connection =>
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                string? activePackageId;
                bool assistantEnabled;
                bool hasPercentages;
                string[]? storedReviewPackageIds;
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = """
                        SELECT active_package_id, assistant_enabled, review_package_ids,
                               EXISTS (SELECT 1 FROM packages WHERE id = $id),
                               review_package_percentages IS NOT NULL
                        FROM app_settings
                        WHERE id = 1;
                        """;
                    command.Parameters.AddWithValue("$id", packageId);
                    using var reader = command.ExecuteReader();
                    if (!reader.Read() || reader.GetInt32(3) != 1)
                    {
                        transaction.Commit();
                        return false;
                    }

                    activePackageId = reader.IsDBNull(0) ? null : reader.GetString(0);
                    assistantEnabled = reader.GetInt32(1) == 1;
                    hasPercentages = reader.GetInt32(4) == 1;
                    try
                    {
                        storedReviewPackageIds = reader.IsDBNull(2)
                            ? null
                            : JsonSerializer.Deserialize<string[]>(reader.GetString(2))
                                ?? throw new JsonException("La liste des paquets est nulle.");
                    }
                    catch (JsonException exception)
                    {
                        throw new LocalStorageException(
                            "La sélection des paquets à réviser est invalide.",
                            exception,
                            LocalStorageErrorKind.Corrupted);
                    }

                    if (storedReviewPackageIds is not null
                        && (storedReviewPackageIds.Any(string.IsNullOrWhiteSpace)
                            || storedReviewPackageIds.Distinct(StringComparer.Ordinal).Count()
                                != storedReviewPackageIds.Length))
                    {
                        throw new LocalStorageException(
                            "La sélection des paquets à réviser est invalide.",
                            new JsonException("La liste des paquets contient des identifiants invalides."),
                            LocalStorageErrorKind.Corrupted);
                    }
                }

                var previousReviewPackageIds = storedReviewPackageIds
                    ?? (activePackageId is { } id ? [id] : []);
                var wasSelected = previousReviewPackageIds.Contains(packageId, StringComparer.Ordinal);
                var reviewPackageIds = previousReviewPackageIds
                    .Where(id => id != packageId)
                    .ToArray();
                if (activePackageId == packageId)
                {
                    activePackageId = reviewPackageIds.FirstOrDefault();
                }

                var hasCardsInReviewPackages = false;
                foreach (var reviewPackageId in reviewPackageIds)
                {
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;
                    command.CommandText = """
                        SELECT EXISTS (
                            SELECT 1 FROM cards WHERE package_id = $package_id AND is_active = 1
                        );
                        """;
                    command.Parameters.AddWithValue("$package_id", reviewPackageId);
                    hasCardsInReviewPackages |= Convert.ToInt32(command.ExecuteScalar()) == 1;
                }

                Execute(connection, transaction, """
                    UPDATE app_settings
                    SET active_package_id = $active_package_id,
                        assistant_enabled = $assistant_enabled,
                        review_package_ids = $review_package_ids,
                        review_package_percentages = CASE
                            WHEN review_package_percentages IS NOT NULL
                                AND $was_selected = 1 THEN $review_package_percentages
                            ELSE review_package_percentages END
                    WHERE id = 1;
                    """,
                    ("$active_package_id", activePackageId),
                    ("$was_selected", wasSelected ? 1 : 0),
                    ("$review_package_percentages", !hasPercentages || !wasSelected || reviewPackageIds.Length == 0
                        ? null : JsonSerializer.Serialize(PackageReviewFrequency.CreateEqual(reviewPackageIds))),
                    ("$assistant_enabled", assistantEnabled && hasCardsInReviewPackages ? 1 : 0),
                    ("$review_package_ids", reviewPackageIds.Length == 0
                        ? null
                        : JsonSerializer.Serialize(reviewPackageIds)));
                var deleted = Execute(
                    connection,
                    transaction,
                    "DELETE FROM packages WHERE id = $id;",
                    ("$id", packageId)) > 0;
                transaction.Commit();
                return deleted;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }
}
