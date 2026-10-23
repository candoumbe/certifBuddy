using System.Globalization;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;
using Microsoft.Data.Sqlite;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class LocalStoreTests
{
    private string _testDirectory = null!;
    private string _databaseFilePath = null!;
    private LocalDatabase _database = null!;
    private LocalStore _store = null!;

    [TestInitialize]
    public void Initialize()
    {
        _testDirectory = Path.Combine(
            Path.GetTempPath(),
            "CertifBuddy.Tests",
            Guid.NewGuid().ToString("N"));
        _databaseFilePath = Path.Combine(_testDirectory, "certif-buddy.db");
        _database = new LocalDatabase(_databaseFilePath);
        _database.Initialize();
        _store = new LocalStore(_database);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_testDirectory))
        {
            Directory.Delete(_testDirectory, recursive: true);
        }
    }

    [TestMethod]
    public void Initialize_CreatesDatabaseSchemaIndexesAndDefaultSettings()
    {
        Assert.IsTrue(File.Exists(_databaseFilePath));

        var tables = QueryStrings("""
            SELECT name FROM sqlite_master
            WHERE type = 'table' AND name NOT LIKE 'sqlite_%'
            ORDER BY name;
            """);
        CollectionAssert.AreEqual(
            new[]
            {
                "app_settings",
                "card_review_state",
                "card_tags",
                "cards",
                "packages",
                "review_events"
            },
            tables.ToArray());
        CollectionAssert.AreEqual(
            new[]
            {
                "ix_card_review_state_due_at",
                "ix_cards_package_position",
                "ix_review_events_card_shown"
            },
            QueryStrings("""
                SELECT name FROM sqlite_master WHERE type = 'index' AND name LIKE 'ix_%'
                ORDER BY name;
                """).ToArray());
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
        Assert.AreEqual(AppSettings.Default, _store.GetSettings());
        Assert.AreEqual(1L, _store.GetSettings().QuestionsPerSeries);
        var expectedColumns = new Dictionary<string, string[]>
        {
            ["packages"] = ["id", "name", "created_at", "updated_at"],
            ["cards"] = ["id", "package_id", "position", "question", "answer", "explanation", "language", "created_at"],
            ["card_tags"] = ["card_id", "tag", "position"],
            ["card_review_state"] = ["card_id", "level", "due_at", "last_reviewed_at"],
            ["review_events"] = ["id", "card_id", "shown_at", "answered_at", "outcome", "level_before", "level_after", "due_at_before", "due_at_after"],
            ["app_settings"] = ["id", "active_package_id", "interval_seconds", "assistant_enabled", "ui_language", "monitor_device_id", "position_x", "position_y", "questions_per_series", "avatar_preset_id", "companion_wandering_enabled"]
        };
        foreach (var (tableName, columns) in expectedColumns)
        {
            CollectionAssert.AreEqual(
                columns,
                QueryStrings($"PRAGMA table_info({tableName});", columnIndex: 1).ToArray());
        }
    }

    [TestMethod]
    public void Initialize_MigratesAnExistingVersionZeroDatabaseToCurrentSchema()
    {
        var existingDatabasePath = Path.Combine(_testDirectory, "version-zero.db");
        using (var connection = OpenRawConnection(existingDatabasePath))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA user_version = 0;";
            command.ExecuteNonQuery();
        }

        var database = new LocalDatabase(existingDatabasePath);
        database.Initialize();

        using var migratedConnection = database.OpenConnection();
        Assert.AreEqual(
            LocalDatabase.CurrentSchemaVersion,
            ExecuteScalarInt32(migratedConnection, "PRAGMA user_version;"));
        Assert.AreEqual(
            6,
            ExecuteScalarInt32(
                migratedConnection,
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%';"));
        Assert.AreEqual(AppSettings.Default, new LocalStore(database).GetSettings());
    }

    [TestMethod]
    public void Initialize_MigratesVersionOneSettingsAndPreservesExistingPackageData()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var settings = AppSettings.Default with
        {
            ActivePackageId = package.Id,
            IntervalSeconds = 1200,
            AssistantEnabled = true,
            UiLanguage = "en",
            MonitorDeviceId = "monitor-1",
            PositionX = 0.25,
            PositionY = 0.75,
            QuestionsPerSeries = 9
        };
        _store.SaveSettings(settings);
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN companion_wandering_enabled;
            ALTER TABLE app_settings DROP COLUMN avatar_preset_id;
            ALTER TABLE app_settings DROP COLUMN questions_per_series;
            PRAGMA user_version = 1;
            """);

        var migratedDatabase = new LocalDatabase(_databaseFilePath);
        migratedDatabase.Initialize();
        var migratedStore = new LocalStore(migratedDatabase);

        Assert.AreEqual(settings with { QuestionsPerSeries = 1 }, migratedStore.GetSettings());
        Assert.AreEqual(package, migratedStore.GetPackage(package.Id));
        Assert.AreEqual(cards[0].Question, migratedStore.GetCards(package.Id).Single().Question);
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
    }

    [TestMethod]
    public void Initialize_MigratesVersionTwoDatabaseAndPreservesSettingsWithInitialAvatarPreset()
    {
        var settings = AppSettings.Default with
        {
            UiLanguage = "en",
            IntervalSeconds = 1200,
            QuestionsPerSeries = 5
        };
        _store.SaveSettings(settings);
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN companion_wandering_enabled;
            ALTER TABLE app_settings DROP COLUMN avatar_preset_id;
            PRAGMA user_version = 2;
            """);

        var migratedDatabase = new LocalDatabase(_databaseFilePath);
        migratedDatabase.Initialize();
        var migratedSettings = new LocalStore(migratedDatabase).GetSettings();

        Assert.AreEqual(
            settings with { AvatarPresetId = AvatarStoryboard.OwlPresetId },
            migratedSettings);
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
    }

    [TestMethod]
    public void Initialize_MigratesVersionThreeSettingsAndDefaultsCompanionWanderingToEnabled()
    {
        var settings = AppSettings.Default with
        {
            UiLanguage = "en",
            IntervalSeconds = 1200,
            QuestionsPerSeries = 5,
            CompanionWanderingEnabled = false
        };
        _store.SaveSettings(settings);
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN companion_wandering_enabled;
            PRAGMA user_version = 3;
            """);

        var migratedDatabase = new LocalDatabase(_databaseFilePath);
        migratedDatabase.Initialize();
        var migratedSettings = new LocalStore(migratedDatabase).GetSettings();

        Assert.AreEqual(settings with { CompanionWanderingEnabled = true }, migratedSettings);
        Assert.AreEqual(4, QueryInt32("PRAGMA user_version;"));
    }

    [TestMethod]
    public void LocalDataPath_UsesTheCurrentUsersLocalApplicationDataFolder()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CertifBuddy",
            "certif-buddy.db");

        Assert.AreEqual(expected, LocalDataPaths.GetDatabaseFilePath());
    }

    [TestMethod]
    public void EveryOpenedConnection_EnablesForeignKeyEnforcement()
    {
        using var firstConnection = _database.OpenConnection();
        using var secondConnection = _database.OpenConnection();

        Assert.AreEqual(1, ExecuteScalarInt32(firstConnection, "PRAGMA foreign_keys;"));
        Assert.AreEqual(1, ExecuteScalarInt32(secondConnection, "PRAGMA foreign_keys;"));
    }

    [TestMethod]
    public void GetPackageSummaries_ReturnsEveryPackageWithItsCardCount()
    {
        Assert.IsEmpty(_store.GetPackageSummaries());
        var (firstPackage, firstCards) = CreatePackageData(cardCount: 2);
        var (secondPackage, secondCards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(firstPackage, firstCards, Utc(2026, 10, 19, 9));
        _store.CreatePackage(secondPackage, secondCards, Utc(2026, 10, 19, 9));

        var summaries = _store.GetPackageSummaries();

        Assert.HasCount(2, summaries);
        Assert.AreEqual(2, summaries.Single(summary => summary.Package.Id == firstPackage.Id).CardCount);
        Assert.AreEqual(1, summaries.Single(summary => summary.Package.Id == secondPackage.Id).CardCount);
        Assert.AreEqual(firstPackage, summaries.Single(summary => summary.Package.Id == firstPackage.Id).Package);
    }

    [TestMethod]
    public void CreateCard_PersistsCardWithInitialReviewState()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        var importedAt = Utc(2026, 10, 19, 9);
        _store.CreatePackage(package, cards, importedAt);
        var createdAt = Utc(2026, 10, 20, 10);

        var created = _store.CreateCard(
            package.Id,
            new CardContent(
                "  Nouvelle question  ",
                "Nouvelle réponse",
                " Explication ",
                "fr-CA",
                [" réseau ", "DNS", "dns"]),
            createdAt);

        Assert.AreEqual(package.Id, created.PackageId);
        Assert.AreEqual(1, created.Position);
        Assert.AreEqual("  Nouvelle question  ", created.Question);
        Assert.AreEqual("Nouvelle réponse", created.Answer);
        Assert.AreEqual(" Explication ", created.Explanation);
        Assert.AreEqual("fr-CA", created.Language);
        CollectionAssert.AreEqual(new[] { "réseau", "DNS" }, created.Tags.ToArray());
        Assert.IsTrue(Guid.TryParseExact(created.Id, "D", out _));
        Assert.AreEqual(
            new CardReviewState(created.Id, 0, createdAt, null),
            _store.GetReviewState(created.Id));
        Assert.AreEqual(
            created.Id,
            _store.GetNextReviewCardId(
                package.Id,
                createdAt,
                excludedCardIds: new HashSet<string>(StringComparer.Ordinal) { cards[0].Id }));

        var reopenedStore = new LocalStore(new LocalDatabase(_databaseFilePath));
        var persisted = reopenedStore.GetCards(package.Id).Single(card => card.Id == created.Id);
        Assert.AreEqual(created.Id, persisted.Id);
        Assert.AreEqual(created.PackageId, persisted.PackageId);
        Assert.AreEqual(created.Position, persisted.Position);
        Assert.AreEqual(created.Question, persisted.Question);
        Assert.AreEqual(created.Answer, persisted.Answer);
        Assert.AreEqual(created.Explanation, persisted.Explanation);
        Assert.AreEqual(created.Language, persisted.Language);
        CollectionAssert.AreEqual(created.Tags.ToArray(), persisted.Tags.ToArray());
        Assert.AreEqual(new CardReviewState(created.Id, 0, createdAt, null),
            reopenedStore.GetReviewState(created.Id));
    }

    [TestMethod]
    public void CreateCard_StorageFailureRollsBackCardAndReviewState()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        ExecuteSql("""
            CREATE TRIGGER reject_card_review_state
            BEFORE INSERT ON card_review_state
            WHEN NEW.level = 0
            BEGIN
                SELECT RAISE(ABORT, 'review state rejected');
            END;
            """);

        Assert.ThrowsExactly<LocalStorageException>(() => _store.CreateCard(
            package.Id,
            new CardContent("New question", "New answer", null, null, []),
            Utc(2026, 10, 20, 10)));

        Assert.HasCount(1, _store.GetCards(package.Id));
        Assert.AreEqual(0, QueryInt32(
            "SELECT COUNT(*) FROM cards WHERE question = 'New question';"));
        Assert.AreEqual(0, QueryInt32(
            "SELECT COUNT(*) FROM card_review_state WHERE card_id NOT IN ($id);",
            ("$id", cards[0].Id)));
    }

    [TestMethod]
    public void UpdateCard_PreservesProgressAndHistory()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        var importedAt = Utc(2026, 10, 19, 9);
        _store.CreatePackage(package, cards, importedAt);
        var review = _store.StartReview(cards[0].Id, Utc(2026, 10, 20, 10));
        _store.CompleteReview(review.Id, Utc(2026, 10, 20, 10, 5), ReviewOutcome.Good);
        var originalCard = _store.GetCards(package.Id).Single();
        var originalState = _store.GetReviewState(originalCard.Id);
        var originalEvents = _store.GetReviewEvents(package.Id);

        Assert.IsTrue(_store.UpdateCard(
            originalCard.Id,
            new CardContent(
                "Question corrigée",
                "Réponse corrigée",
                "Nouvelle explication",
                "en-GB",
                ["updated", "new"])));

        var reopenedStore = new LocalStore(new LocalDatabase(_databaseFilePath));
        var updated = reopenedStore.GetCards(package.Id).Single();
        Assert.AreEqual(originalCard.Id, updated.Id);
        Assert.AreEqual(originalCard.PackageId, updated.PackageId);
        Assert.AreEqual(originalCard.Position, updated.Position);
        Assert.AreEqual(originalCard.CreatedAt, updated.CreatedAt);
        Assert.AreEqual("Question corrigée", updated.Question);
        Assert.AreEqual("Réponse corrigée", updated.Answer);
        Assert.AreEqual("Nouvelle explication", updated.Explanation);
        Assert.AreEqual("en-GB", updated.Language);
        CollectionAssert.AreEqual(new[] { "updated", "new" }, updated.Tags.ToArray());
        Assert.AreEqual(originalState, reopenedStore.GetReviewState(originalCard.Id));
        CollectionAssert.AreEqual(
            originalEvents.ToArray(),
            reopenedStore.GetReviewEvents(package.Id).ToArray());
    }

    [TestMethod]
    public void UpdateCard_StorageFailureRollsBackContentAndTags()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = _store.StartReview(cards[0].Id, Utc(2026, 10, 20, 10));
        _store.CompleteReview(review.Id, Utc(2026, 10, 20, 10, 5), ReviewOutcome.Good);
        var originalCard = _store.GetCards(package.Id).Single();
        var originalState = _store.GetReviewState(originalCard.Id);
        var originalEvents = _store.GetReviewEvents(package.Id);
        ExecuteSql("""
            CREATE TRIGGER reject_card_tag
            BEFORE INSERT ON card_tags
            WHEN NEW.tag = 'rejected'
            BEGIN
                SELECT RAISE(ABORT, 'tag rejected');
            END;
            """);

        Assert.ThrowsExactly<LocalStorageException>(() => _store.UpdateCard(
            originalCard.Id,
            new CardContent("Unsaved question", "Unsaved answer", null, null, ["rejected"])));

        var unchanged = _store.GetCards(package.Id).Single();
        Assert.AreEqual(originalCard.Id, unchanged.Id);
        Assert.AreEqual(originalCard.Question, unchanged.Question);
        Assert.AreEqual(originalCard.Answer, unchanged.Answer);
        Assert.AreEqual(originalCard.Explanation, unchanged.Explanation);
        Assert.AreEqual(originalCard.Language, unchanged.Language);
        CollectionAssert.AreEqual(originalCard.Tags.ToArray(), unchanged.Tags.ToArray());
        Assert.AreEqual(originalState, _store.GetReviewState(originalCard.Id));
        CollectionAssert.AreEqual(originalEvents.ToArray(), _store.GetReviewEvents(package.Id).ToArray());
    }

    [TestMethod]
    public void UpdateCard_InvalidContentLeavesPersistedCardUnchanged()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var original = _store.GetCards(package.Id).Single();

        Assert.ThrowsExactly<ArgumentException>(() => _store.UpdateCard(
            original.Id,
            new CardContent(" ", "Invalid answer", null, null, [])));

        var unchanged = _store.GetCards(package.Id).Single();
        Assert.AreEqual(original.Id, unchanged.Id);
        Assert.AreEqual(original.Question, unchanged.Question);
        Assert.AreEqual(original.Answer, unchanged.Answer);
        CollectionAssert.AreEqual(original.Tags.ToArray(), unchanged.Tags.ToArray());
    }

    [TestMethod]
    public void UpdateCard_MissingCardReturnsFalse()
    {
        Assert.IsFalse(_store.UpdateCard(
            Guid.NewGuid().ToString("D"),
            new CardContent("Question", "Answer", null, null, [])));
        Assert.IsEmpty(_store.GetPackages());
    }

    [TestMethod]
    public void UpdateCard_DuringOpenReviewDoesNotCreateAnotherReviewEvent()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var openReview = _store.StartReview(cards[0].Id, Utc(2026, 10, 20, 10));
        var stateBeforeUpdate = _store.GetReviewState(cards[0].Id);

        Assert.IsTrue(_store.UpdateCard(
            cards[0].Id,
            new CardContent("Corrected question", "Corrected answer", null, null, [])));

        var eventsAfterUpdate = _store.GetReviewEvents(package.Id);
        Assert.HasCount(1, eventsAfterUpdate);
        Assert.AreEqual(openReview, eventsAfterUpdate.Single());
        Assert.AreEqual(stateBeforeUpdate, _store.GetReviewState(cards[0].Id));
    }

    [TestMethod]
    public void SaveSettings_SelectsOnePackageAndPersistsSelectionWithoutChangingOthers()
    {
        var (selectedPackage, selectedCards) = CreatePackageData(cardCount: 1);
        var (otherPackage, otherCards) = CreatePackageData(cardCount: 2);
        _store.CreatePackage(selectedPackage, selectedCards, Utc(2026, 10, 19, 9));
        _store.CreatePackage(otherPackage, otherCards, Utc(2026, 10, 19, 9));

        _store.SaveSettings(AppSettings.Default with { ActivePackageId = selectedPackage.Id });

        var reopenedDatabase = new LocalDatabase(_databaseFilePath);
        reopenedDatabase.Initialize();
        var reopenedStore = new LocalStore(reopenedDatabase);
        Assert.AreEqual(selectedPackage.Id, reopenedStore.GetSettings().ActivePackageId);
        Assert.AreEqual(selectedPackage, reopenedStore.GetPackage(selectedPackage.Id));
        Assert.AreEqual(otherPackage, reopenedStore.GetPackage(otherPackage.Id));
        Assert.HasCount(1, reopenedStore.GetCards(selectedPackage.Id));
        Assert.HasCount(2, reopenedStore.GetCards(otherPackage.Id));
    }

    [TestMethod]
    public void RenamePackage_TrimsValidNamesAndRejectsNamesOutsideOneToOneHundredCharacters()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));

        Assert.IsTrue(_store.RenamePackage(package.Id, "  x  "));
        Assert.AreEqual("x", _store.GetPackage(package.Id)!.Name);
        Assert.IsTrue(_store.RenamePackage(package.Id, $"  {new string('n', 100)}  "));
        Assert.AreEqual(new string('n', 100), _store.GetPackage(package.Id)!.Name);

        Assert.ThrowsExactly<ArgumentException>(() => _store.RenamePackage(package.Id, "   "));
        Assert.ThrowsExactly<ArgumentException>(
            () => _store.RenamePackage(package.Id, new string('n', 101)));
        Assert.AreEqual(new string('n', 100), _store.GetPackage(package.Id)!.Name);

        var reopenedDatabase = new LocalDatabase(_databaseFilePath);
        reopenedDatabase.Initialize();
        Assert.AreEqual(new string('n', 100), new LocalStore(reopenedDatabase).GetPackage(package.Id)!.Name);
    }

    [TestMethod]
    public void RenamePackage_UsesUnicodeCharacterCountConsistentWithSqlite()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var oneHundredCharacters = string.Concat(Enumerable.Repeat("😀", 100));

        Assert.IsTrue(_store.RenamePackage(package.Id, oneHundredCharacters));
        Assert.AreEqual(oneHundredCharacters, _store.GetPackage(package.Id)!.Name);
        Assert.ThrowsExactly<ArgumentException>(
            () => _store.RenamePackage(package.Id, string.Concat(oneHundredCharacters, "😀")));
    }

    [TestMethod]
    public void DeletePackage_RemovesOnlyTargetAndItsCardsTagsReviewStatesAndEvents()
    {
        var (deletedPackage, deletedCards) = CreatePackageData(cardCount: 2);
        var (retainedPackage, retainedCards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(deletedPackage, deletedCards, Utc(2026, 10, 19, 9));
        _store.CreatePackage(retainedPackage, retainedCards, Utc(2026, 10, 19, 9));
        _store.StartReview(deletedCards[0].Id, Utc(2026, 10, 19, 10));
        _store.StartReview(retainedCards[0].Id, Utc(2026, 10, 19, 10));
        _store.SaveSettings(AppSettings.Default with
        {
            ActivePackageId = deletedPackage.Id,
            AssistantEnabled = true
        });

        Assert.IsTrue(_store.DeletePackage(deletedPackage.Id));

        Assert.IsNull(_store.GetPackage(deletedPackage.Id));
        Assert.IsEmpty(_store.GetCards(deletedPackage.Id));
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM card_tags WHERE card_id IN ($first, $second);",
            ("$first", deletedCards[0].Id), ("$second", deletedCards[1].Id)));
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM card_review_state WHERE card_id IN ($first, $second);",
            ("$first", deletedCards[0].Id), ("$second", deletedCards[1].Id)));
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM review_events WHERE card_id IN ($first, $second);",
            ("$first", deletedCards[0].Id), ("$second", deletedCards[1].Id)));
        Assert.AreEqual(retainedPackage, _store.GetPackage(retainedPackage.Id));
        Assert.HasCount(1, _store.GetCards(retainedPackage.Id));
        Assert.HasCount(1, _store.GetReviewEvents(retainedPackage.Id));
        Assert.AreEqual(AppSettings.Default with
        {
            ActivePackageId = null,
            AssistantEnabled = false
        }, _store.GetSettings());

        var reopenedDatabase = new LocalDatabase(_databaseFilePath);
        reopenedDatabase.Initialize();
        var reopenedStore = new LocalStore(reopenedDatabase);
        Assert.AreEqual(AppSettings.Default with
        {
            ActivePackageId = null,
            AssistantEnabled = false
        }, reopenedStore.GetSettings());
        Assert.AreEqual(retainedPackage, reopenedStore.GetPackage(retainedPackage.Id));
    }

    [TestMethod]
    public void DeletePackage_NonActivePackageKeepsActivePackageAndAssistantEnabled()
    {
        var (activePackage, activeCards) = CreatePackageData(cardCount: 1);
        var (otherPackage, otherCards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(activePackage, activeCards, Utc(2026, 10, 19, 9));
        _store.CreatePackage(otherPackage, otherCards, Utc(2026, 10, 19, 9));
        var activeSettings = AppSettings.Default with
        {
            ActivePackageId = activePackage.Id,
            AssistantEnabled = true
        };
        _store.SaveSettings(activeSettings);

        Assert.IsTrue(_store.DeletePackage(otherPackage.Id));

        Assert.AreEqual(activeSettings, _store.GetSettings());
        Assert.AreEqual(activePackage, _store.GetPackage(activePackage.Id));
        Assert.IsNull(_store.GetPackage(otherPackage.Id));
    }

    [TestMethod]
    public void DeleteCard_RemovesOnlyTargetCardAndRecalculatesHistoryAndStatistics()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);
        var (otherPackage, otherCards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        _store.CreatePackage(otherPackage, otherCards, Utc(2026, 10, 19, 9));
        var targetReview = _store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        _store.CompleteReview(targetReview.Id, Utc(2026, 10, 19, 10, 1), ReviewOutcome.Good);
        var retainedReview = _store.StartReview(cards[1].Id, Utc(2026, 10, 19, 11));
        _store.CompleteReview(retainedReview.Id, Utc(2026, 10, 19, 11, 1), ReviewOutcome.Hard);
        var otherReview = _store.StartReview(otherCards[0].Id, Utc(2026, 10, 19, 12));
        _store.CompleteReview(otherReview.Id, Utc(2026, 10, 19, 12, 1), ReviewOutcome.Easy);

        Assert.IsTrue(_store.DeleteCard(package.Id, cards[0].Id));

        Assert.AreEqual(package, _store.GetPackage(package.Id));
        Assert.AreEqual(otherPackage, _store.GetPackage(otherPackage.Id));
        Assert.HasCount(1, _store.GetCards(package.Id));
        Assert.AreEqual(cards[1].Id, _store.GetCards(package.Id).Single().Id);
        Assert.IsNull(_store.GetReviewState(cards[0].Id));
        Assert.AreEqual(0, QueryInt32(
            "SELECT COUNT(*) FROM card_tags WHERE card_id = $card_id;",
            ("$card_id", cards[0].Id)));
        Assert.AreEqual(0, QueryInt32(
            "SELECT COUNT(*) FROM review_events WHERE card_id = $card_id;",
            ("$card_id", cards[0].Id)));
        Assert.AreEqual(retainedReview.Id, _store.GetReviewEvents(package.Id).Single().Id);
        Assert.AreEqual(otherReview.Id, _store.GetReviewEvents(otherPackage.Id).Single().Id);
        Assert.AreEqual(1, _store.GetPackageSummaries().Single(
            summary => summary.Package.Id == package.Id).CardCount);

        var statistics = _store.GetReviewStatistics(package.Id, Utc(2026, 10, 20, 9));
        Assert.AreEqual(1, statistics.Presented);
        Assert.AreEqual(0, statistics.Good);
        Assert.AreEqual(1, statistics.Hard);

        Assert.ThrowsExactly<LocalStorageException>(() =>
            _store.CompleteReview(
                targetReview.Id,
                Utc(2026, 10, 19, 10, 2),
                ReviewOutcome.Easy));
        Assert.AreEqual(retainedReview.Id, _store.GetReviewEvents(package.Id).Single().Id);
    }

    [TestMethod]
    public void DeleteCard_LastCardLeavesPackageAndRemovesItsHistory()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = _store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));

        Assert.IsTrue(_store.DeleteCard(package.Id, cards[0].Id));

        Assert.AreEqual(package, _store.GetPackage(package.Id));
        Assert.IsEmpty(_store.GetCards(package.Id));
        Assert.IsEmpty(_store.GetReviewEvents(package.Id));
        Assert.IsNull(_store.GetReviewState(cards[0].Id));
        Assert.IsNull(_store.GetNextReviewCardId(package.Id, Utc(2026, 10, 19, 10)));
        Assert.ThrowsExactly<LocalStorageException>(() =>
            _store.CompleteReview(
                review.Id,
                Utc(2026, 10, 19, 10, 1),
                ReviewOutcome.Good));
        Assert.ThrowsExactly<LocalStorageException>(() =>
            _store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10, 2)));
    }

    [TestMethod]
    public void DeleteCard_ReturnsFalseWhenCardIsOutsideTheRequestedPackage()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        var (otherPackage, otherCards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        _store.CreatePackage(otherPackage, otherCards, Utc(2026, 10, 19, 9));

        Assert.IsFalse(_store.DeleteCard(package.Id, otherCards[0].Id));

        Assert.HasCount(1, _store.GetCards(package.Id));
        Assert.HasCount(1, _store.GetCards(otherPackage.Id));
    }

    [TestMethod]
    public void DeleteCard_RejectsBlankIdentifiers()
    {
        Assert.ThrowsExactly<ArgumentException>(() => _store.DeleteCard(" ", Guid.NewGuid().ToString("D")));
        Assert.ThrowsExactly<ArgumentException>(() => _store.DeleteCard(Guid.NewGuid().ToString("D"), " "));
    }

    [TestMethod]
    public void DeleteCard_RollsBackCardProgressAndHistoryWhenCascadeFails()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = _store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        ExecuteSql("""
            CREATE TRIGGER reject_review_event_delete
            BEFORE DELETE ON review_events
            BEGIN
                SELECT RAISE(ABORT, 'test rollback');
            END;
            """);

        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.DeleteCard(package.Id, cards[0].Id));

        Assert.AreEqual(package, _store.GetPackage(package.Id));
        Assert.HasCount(2, _store.GetCards(package.Id));
        Assert.IsNotNull(_store.GetReviewState(cards[0].Id));
        Assert.AreEqual(2, QueryInt32(
            "SELECT COUNT(*) FROM card_tags WHERE card_id = $card_id;",
            ("$card_id", cards[0].Id)));
        Assert.AreEqual(review.Id, _store.GetReviewEvents(package.Id).Single().Id);
    }

    [TestMethod]
    public void CreatePackage_PersistsCardsTagsAndInitialReviewStatesInPositionOrder()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);

        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));

        CollectionAssert.AreEqual(new[] { package }, _store.GetPackages().ToArray());
        var storedCards = _store.GetCards(package.Id);
        CollectionAssert.AreEqual(new[] { "Question 0", "Question 1" }, storedCards.Select(card => card.Question).ToArray());
        CollectionAssert.AreEqual(new[] { "first", "second" }, storedCards[0].Tags.ToArray());
        CollectionAssert.AreEqual(new[] { "last" }, storedCards[1].Tags.ToArray());
        foreach (var card in storedCards)
        {
            Assert.AreEqual(new CardReviewState(
                card.Id,
                0,
                Utc(2026, 10, 19, 9),
                null), _store.GetReviewState(card.Id));
        }
    }

    [TestMethod]
    public void CreatePackage_RejectsEmptyAndOversizedPackagesWithoutWriting()
    {
        var (package, _) = CreatePackageData(cardCount: 1);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => _store.CreatePackage(package, Array.Empty<CardRecord>(), Utc(2026, 10, 19, 9)));

        var tooManyCards = Enumerable.Range(0, 5001)
            .Select(position => CreateCard(package.Id, position))
            .ToArray();
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => _store.CreatePackage(package, tooManyCards, Utc(2026, 10, 19, 9)));
        Assert.IsEmpty(_store.GetPackages());
    }

    [TestMethod]
    public void CreatePackage_RollsBackPackageAndCardsWhenOneCardViolatesConstraints()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);
        var invalidCards = cards
            .Select(card => card.Position == 1 ? card with { Question = " " } : card)
            .ToArray();

        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.CreatePackage(package, invalidCards, Utc(2026, 10, 19, 9)));

        Assert.IsEmpty(_store.GetPackages());
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM cards;"));
    }

    [TestMethod]
    public void CreatePackage_RejectsNonV4IdentifiersBeforeWriting()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);

        foreach (var invalidId in new[] { Guid.Empty.ToString("D"), "00000000-0000-1000-8000-000000000001" })
        {
            var invalidPackage = package with { Id = invalidId };
            Assert.ThrowsExactly<ArgumentException>(
                () => _store.CreatePackage(invalidPackage, cards, Utc(2026, 10, 19, 9)));
        }

        Assert.IsEmpty(_store.GetPackages());
    }

    [TestMethod]
    public void CreatePackage_NormalizesPersistedTimestampsToUtc()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        var localOffset = TimeSpan.FromHours(2);
        var offsetPackage = package with
        {
            CreatedAt = new DateTimeOffset(2026, 10, 19, 10, 0, 0, localOffset),
            UpdatedAt = new DateTimeOffset(2026, 10, 19, 11, 0, 0, localOffset)
        };
        var importedAt = new DateTimeOffset(2026, 10, 19, 12, 0, 0, localOffset);

        _store.CreatePackage(offsetPackage, cards, importedAt);

        Assert.AreEqual(Utc(2026, 10, 19, 8), _store.GetPackage(package.Id)!.CreatedAt);
        Assert.AreEqual(Utc(2026, 10, 19, 9), _store.GetPackage(package.Id)!.UpdatedAt);
        Assert.AreEqual(Utc(2026, 10, 19, 10), _store.GetReviewState(cards[0].Id)!.DueAt);
        Assert.AreEqual(TimeSpan.Zero, _store.GetPackage(package.Id)!.CreatedAt.Offset);
    }

    [TestMethod]
    public void SaveSettings_PersistsValidValuesAndRejectsConstraintViolations()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var settings = new AppSettings(
            package.Id,
            7200,
            true,
            "en",
            "monitor-1",
            0.0,
            1.0,
            3_000_000_000L);

        _store.SaveSettings(settings);

        Assert.AreEqual(settings, _store.GetSettings());
        _store.SaveSettings(settings with { IntervalSeconds = 60 });
        Assert.AreEqual(60, _store.GetSettings().IntervalSeconds);
        _store.SaveSettings(settings with { IntervalSeconds = 600 });
        Assert.AreEqual(600, _store.GetSettings().IntervalSeconds);
        _store.SaveSettings(settings);
        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.SaveSettings(settings with { IntervalSeconds = 59 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.SaveSettings(settings with { IntervalSeconds = 61 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.SaveSettings(settings with { IntervalSeconds = 7199 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.SaveSettings(settings with { IntervalSeconds = 7201 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.SaveSettings(settings with { QuestionsPerSeries = 0 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.SaveSettings(settings with { QuestionsPerSeries = -1 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.SaveSettings(settings with { UiLanguage = "fr-FR" }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.SaveSettings(settings with { PositionX = 1.01 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.SaveSettings(settings with { PositionY = -0.01 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.SaveSettings(settings with { AvatarPresetId = "preset-unapproved" }));
        Assert.AreEqual(settings, _store.GetSettings());
    }

    [TestMethod]
    public void SaveSettings_PersistsCompanionWanderingPreferenceAcrossRestart()
    {
        foreach (var enabled in new[] { false, true })
        {
            var settings = AppSettings.Default with { CompanionWanderingEnabled = enabled };
            _store.SaveSettings(settings);

            var reopenedDatabase = new LocalDatabase(_databaseFilePath);
            reopenedDatabase.Initialize();

            Assert.AreEqual(
                settings,
                new LocalStore(reopenedDatabase).GetSettings(),
                $"The walking preference should remain {enabled} after restart.");
        }
    }

    [TestMethod]
    public void SaveSettings_PersistsEveryApprovedAvatarPresetAcrossRestart()
    {
        foreach (var presetId in AvatarStoryboard.PresetIds)
        {
            var settings = AppSettings.Default with { AvatarPresetId = presetId };
            _store.SaveSettings(settings);

            var reopenedDatabase = new LocalDatabase(_databaseFilePath);
            reopenedDatabase.Initialize();

            Assert.AreEqual(
                presetId,
                new LocalStore(reopenedDatabase).GetSettings().AvatarPresetId);
        }
    }

    [TestMethod]
    public void SaveSettings_PersistsInt64QuestionCountsAcrossRestart()
    {
        var settings = AppSettings.Default with { QuestionsPerSeries = long.MaxValue };
        _store.SaveSettings(settings);

        var reopenedDatabase = new LocalDatabase(_databaseFilePath);
        reopenedDatabase.Initialize();

        Assert.AreEqual(
            long.MaxValue,
            new LocalStore(reopenedDatabase).GetSettings().QuestionsPerSeries);
    }

    [TestMethod]
    public void SaveSettings_StorageFailureReportsErrorAndKeepsPreviousSettings()
    {
        var previousSettings = AppSettings.Default with { QuestionsPerSeries = 12 };
        _store.SaveSettings(previousSettings);
        ExecuteSql("""
            CREATE TRIGGER reject_app_settings_update
            BEFORE UPDATE ON app_settings
            BEGIN
                SELECT RAISE(ABORT, 'settings write rejected');
            END;
            """);

        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.SaveSettings(previousSettings with
            {
                QuestionsPerSeries = 14,
                IntervalSeconds = 1200,
                AvatarPresetId = AvatarStoryboard.FoxPresetId
            }));

        Assert.AreEqual(previousSettings, _store.GetSettings());
    }

    [TestMethod]
    public void SaveCompanionPosition_PersistsMonitorAndPositionAcrossRestartWithoutChangingOtherSettings()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var settings = new AppSettings(package.Id, 1200, true, "en", null, null, null);
        _store.SaveSettings(settings);

        _store.SaveCompanionPosition(@"\\.\DISPLAY2", new NormalizedPosition(0.25, 1));

        var reopenedDatabase = new LocalDatabase(_databaseFilePath);
        reopenedDatabase.Initialize();
        Assert.AreEqual(
            settings with { MonitorDeviceId = @"\\.\DISPLAY2", PositionX = 0.25, PositionY = 1 },
            new LocalStore(reopenedDatabase).GetSettings());
    }

    [TestMethod]
    [DataRow("", 0.5, 0.5)]
    [DataRow(" ", 0.5, 0.5)]
    [DataRow("monitor", -0.01, 0.5)]
    [DataRow("monitor", 0.5, 1.01)]
    [DataRow("monitor", double.NaN, 0.5)]
    [DataRow("monitor", 0.5, double.PositiveInfinity)]
    public void SaveCompanionPosition_RejectsInvalidValuesAndKeepsPreviousPosition(
        string monitorDeviceId,
        double x,
        double y)
    {
        _store.SaveCompanionPosition("monitor-1", new NormalizedPosition(0.1, 0.2));

        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.SaveCompanionPosition(monitorDeviceId, new NormalizedPosition(x, y)));

        var settings = _store.GetSettings();
        Assert.AreEqual("monitor-1", settings.MonitorDeviceId);
        Assert.AreEqual(0.1, settings.PositionX);
        Assert.AreEqual(0.2, settings.PositionY);
    }

    [TestMethod]
    public void SaveSettings_EnforcesSingletonAndExistingActivePackage()
    {
        var (package, _) = CreatePackageData(cardCount: 1);

        Assert.ThrowsExactly<SqliteException>(
            () => ExecuteSql("""
                INSERT INTO app_settings (id, interval_seconds, assistant_enabled, ui_language)
                VALUES (2, 600, 0, 'fr');
                """));
        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.SaveSettings(AppSettings.Default with
            {
                ActivePackageId = Guid.NewGuid().ToString("D")
            }));

        Assert.AreEqual(AppSettings.Default, _store.GetSettings());
        Assert.IsNull(_store.GetPackage(package.Id));
    }

    [TestMethod]
    public void SaveSettings_RefusesToEnableAssistantWithoutActivePackage()
    {
        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.SaveSettings(AppSettings.Default with { AssistantEnabled = true }));

        Assert.AreEqual(AppSettings.Default, _store.GetSettings());
    }

    [TestMethod]
    public void SaveSettings_RefusesToEnableAssistantForAnEmptyPackage()
    {
        var (package, _) = CreatePackageData(cardCount: 1);
        ExecuteSql(
            """
            INSERT INTO packages (id, name, created_at, updated_at)
            VALUES ($id, $name, $created_at, $updated_at);
            """,
            ("$id", package.Id),
            ("$name", package.Name),
            ("$created_at", "2026-10-19T08:00:00.000Z"),
            ("$updated_at", "2026-10-19T08:00:00.000Z"));

        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.SaveSettings(AppSettings.Default with
            {
                ActivePackageId = package.Id,
                AssistantEnabled = true
            }));

        Assert.AreEqual(AppSettings.Default, _store.GetSettings());
        Assert.AreEqual(0, _store.GetPackageSummaries().Single().CardCount);
    }

    [TestMethod]
    public void Schema_EnforcesPackageCardTagReviewAndSingletonConstraints()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var card = cards[0];

        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("INSERT INTO packages VALUES ($id, ' ', $created, $updated);",
                ("$id", Guid.NewGuid().ToString("D")),
                ("$created", "2026-10-19T09:00:00.000Z"),
                ("$updated", "2026-10-19T09:00:00.000Z")));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("INSERT INTO packages VALUES ($id, $name, $created, $updated);",
                ("$id", Guid.NewGuid().ToString("D")),
                ("$name", new string('x', 101)),
                ("$created", "2026-10-19T09:00:00.000Z"),
                ("$updated", "2026-10-19T09:00:00.000Z")));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("""
                INSERT INTO cards (id, package_id, position, question, answer, created_at)
                VALUES ($id, $package_id, -1, 'question', 'answer', $created);
                """,
                ("$id", Guid.NewGuid().ToString("D")),
                ("$package_id", package.Id),
                ("$created", "2026-10-19T09:00:00.000Z")));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("""
                INSERT INTO cards (id, package_id, position, question, answer, created_at)
                VALUES ($id, $package_id, 1, 'question', ' ', $created);
                """,
                ("$id", Guid.NewGuid().ToString("D")),
                ("$package_id", package.Id),
                ("$created", "2026-10-19T09:00:00.000Z")));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("""
                INSERT INTO cards (id, package_id, position, question, answer, created_at)
                VALUES ($id, $package_id, 0, 'duplicate', 'answer', $created);
                """,
                ("$id", Guid.NewGuid().ToString("D")),
                ("$package_id", package.Id),
                ("$created", "2026-10-19T09:00:00.000Z")));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("INSERT INTO card_tags (card_id, tag, position) VALUES ($id, ' ', 0);",
                ("$id", card.Id)));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("INSERT INTO card_tags (card_id, tag, position) VALUES ($id, $tag, 0);",
                ("$id", card.Id),
                ("$tag", new string('x', 65))));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("INSERT INTO card_tags (card_id, tag, position) VALUES ($id, 'negative', -1);",
                ("$id", card.Id)));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("INSERT INTO card_tags (card_id, tag, position) VALUES ($id, 'orphan', 0);",
                ("$id", Guid.NewGuid().ToString("D"))));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("""
                INSERT INTO card_review_state (card_id, level, due_at)
                VALUES ($id, 0, '2026-10-19T09:00:00.000Z');
                """,
                ("$id", Guid.NewGuid().ToString("D"))));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("UPDATE card_review_state SET level = 6 WHERE card_id = $id;",
                ("$id", card.Id)));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("""
                INSERT INTO review_events (
                    id, card_id, shown_at, outcome, level_before, due_at_before
                ) VALUES ($id, $card_id, $shown, 'unknown', 0, $due);
                """,
                ("$id", Guid.NewGuid().ToString("D")),
                ("$card_id", card.Id),
                ("$shown", "2026-10-19T10:00:00.000Z"),
                ("$due", "2026-10-19T09:00:00.000Z")));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("""
                INSERT INTO review_events (
                    id, card_id, shown_at, outcome, level_before, due_at_before
                ) VALUES ($id, $card_id, $shown, 'again', 0, $due);
                """,
                ("$id", Guid.NewGuid().ToString("D")),
                ("$card_id", Guid.NewGuid().ToString("D")),
                ("$shown", "2026-10-19T10:00:00.000Z"),
                ("$due", "2026-10-19T09:00:00.000Z")));
        Assert.ThrowsExactly<SqliteException>(() => ExecuteSql("DELETE FROM app_settings WHERE id = 1;"));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("""
                INSERT INTO cards (id, package_id, position, question, answer, created_at)
                VALUES ($id, $package_id, 2, 'question', 'answer', $created);
                """,
                ("$id", Guid.NewGuid().ToString("D")),
                ("$package_id", Guid.NewGuid().ToString("D")),
                ("$created", "2026-10-19T09:00:00.000Z")));
    }

    [TestMethod]
    public void DeletePackage_CascadesCardsTagsReviewStateEventsAndClearsSelection()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = _store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        _store.SaveSettings(AppSettings.Default with { ActivePackageId = package.Id });

        Assert.IsTrue(_store.DeletePackage(package.Id));

        Assert.IsNull(_store.GetPackage(package.Id));
        Assert.IsEmpty(_store.GetCards(package.Id));
        Assert.IsNull(_store.GetReviewState(cards[0].Id));
        Assert.IsEmpty(_store.GetReviewEvents(package.Id));
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM card_tags WHERE card_id = $id;", ("$id", cards[0].Id)));
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM review_events WHERE id = $id;", ("$id", review.Id)));
        Assert.IsNull(_store.GetSettings().ActivePackageId);
        Assert.IsFalse(_store.DeletePackage(package.Id));
    }

    [TestMethod]
    public void StartReview_CreatesOpenEventWithTheCurrentReviewStateSnapshot()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var shownAt = Utc(2026, 10, 19, 10);

        var review = _store.StartReview(cards[0].Id, shownAt);

        Assert.AreEqual(cards[0].Id, review.CardId);
        Assert.AreEqual(shownAt, review.ShownAt);
        Assert.IsNull(review.AnsweredAt);
        Assert.IsNull(review.Outcome);
        Assert.AreEqual(0, review.LevelBefore);
        Assert.IsNull(review.LevelAfter);
        Assert.AreEqual(Utc(2026, 10, 19, 9), review.DueAtBefore);
        Assert.IsNull(review.DueAtAfter);
        Assert.ThrowsExactly<LocalStorageException>(
            () => _store.StartReview(Guid.NewGuid().ToString("D"), shownAt));
    }

    [TestMethod]
    public void GetReviewEvents_ReturnsEventsInShownTimeOrder()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var later = _store.StartReview(cards[0].Id, Utc(2026, 10, 19, 11));
        var earlier = _store.StartReview(cards[1].Id, Utc(2026, 10, 19, 10));

        CollectionAssert.AreEqual(
            new[] { earlier.Id, later.Id },
            _store.GetReviewEvents(package.Id).Select(item => item.Id).ToArray());
    }

    [TestMethod]
    public void GetReviewTimelineStatistics_FiltersByPackageOrGlobalScopeAndLocalDateRange()
    {
        var firstDay = new DateOnly(2026, 10, 5);
        var (firstPackage, firstCards) = CreatePackageData(cardCount: 2);
        var (secondPackage, secondCards) = CreatePackageData(cardCount: 1);
        var createdAt = Utc(2026, 10, 4, 9);
        _store.CreatePackage(firstPackage, firstCards, createdAt);
        _store.CreatePackage(secondPackage, secondCards, createdAt);

        var firstPackageReview = _store.StartReview(firstCards[0].Id, Utc(2026, 10, 5, 4));
        _store.CompleteReview(
            firstPackageReview.Id,
            Utc(2026, 10, 5, 4, 1),
            ReviewOutcome.Good);
        var outsideRangeReview = _store.StartReview(firstCards[1].Id, Utc(2026, 10, 6, 4));
        _store.CompleteReview(
            outsideRangeReview.Id,
            Utc(2026, 10, 6, 4, 1),
            ReviewOutcome.Passed);
        var secondPackageReview = _store.StartReview(secondCards[0].Id, Utc(2026, 10, 5, 5));
        _store.CompleteReview(
            secondPackageReview.Id,
            Utc(2026, 10, 5, 5, 1),
            ReviewOutcome.Easy);

        var packageTimeline = _store.GetReviewTimelineStatistics(
            firstPackage.Id,
            firstDay,
            firstDay,
            TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"));
        var globalTimeline = _store.GetReviewTimelineStatistics(
            null,
            firstDay,
            firstDay,
            TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"));

        var packagePeriod = Assert.ContainsSingle(packageTimeline.Periods);
        Assert.AreEqual(1, packagePeriod.Presented);
        Assert.AreEqual(1, packagePeriod.Good);
        Assert.AreEqual(0, packagePeriod.Passed);
        Assert.AreEqual(0, packagePeriod.Easy);

        var globalPeriod = Assert.ContainsSingle(globalTimeline.Periods);
        Assert.AreEqual(2, globalPeriod.Presented);
        Assert.AreEqual(1, globalPeriod.Good);
        Assert.AreEqual(1, globalPeriod.Easy);
        Assert.AreEqual(0, globalPeriod.Passed);
    }

    [TestMethod]
    public void GetReviewTimelineStatistics_ReturnsEmptyPeriodsForDeletedPackage()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var filter = new ReviewTimelineFilter(
            package.Id,
            new DateOnly(2026, 10, 19),
            new DateOnly(2026, 10, 19));

        Assert.IsTrue(_store.DeletePackage(package.Id));

        var result = _store.GetReviewTimelineStatistics(
            filter.PackageId,
            filter.StartDate,
            filter.EndDate,
            TimeZoneInfo.Utc);

        var period = Assert.ContainsSingle(result.Periods);
        Assert.AreEqual(0, period.Presented);
        Assert.AreEqual(0, period.Again);
        Assert.AreEqual(0, period.Hard);
        Assert.AreEqual(0, period.Good);
        Assert.AreEqual(0, period.Easy);
        Assert.AreEqual(0, period.Passed);
        Assert.AreEqual(0, period.NoResult);
        Assert.AreEqual(0, period.InProgress);
    }

    [TestMethod]
    public void GetReviewTimelineStatistics_DoesNotChangeActiveReviewPackage()
    {
        var (activePackage, activeCards) = CreatePackageData(cardCount: 1);
        var (filteredPackage, filteredCards) = CreatePackageData(cardCount: 1);
        var shownAt = Utc(2026, 10, 19, 9);
        _store.CreatePackage(activePackage, activeCards, shownAt);
        _store.CreatePackage(filteredPackage, filteredCards, shownAt);
        _store.SaveSettings(AppSettings.Default with { ActivePackageId = activePackage.Id });

        var review = _store.StartReview(filteredCards[0].Id, shownAt);
        _store.CompleteReview(review.Id, shownAt.AddMinutes(1), ReviewOutcome.Good);
        var filter = new ReviewTimelineFilter(
            filteredPackage.Id,
            new DateOnly(2026, 10, 19),
            new DateOnly(2026, 10, 19));

        var result = _store.GetReviewTimelineStatistics(
            filter.PackageId,
            filter.StartDate,
            filter.EndDate,
            TimeZoneInfo.Utc);

        Assert.AreEqual(1, Assert.ContainsSingle(result.Periods).Good);
        Assert.AreEqual(activePackage.Id, _store.GetSettings().ActivePackageId);
    }

    [TestMethod]
    public void GetReviewStatistics_ReturnsExactPackageEventCountsAndReviewStates()
    {
        var now = Utc(2026, 10, 19, 10);
        var (package, cards) = CreatePackageData(cardCount: 7);
        _store.CreatePackage(package, cards, now.AddDays(-1));

        var again = _store.StartReview(cards[0].Id, now.AddMinutes(-10));
        _store.CompleteReview(again.Id, now.AddMinutes(-2), ReviewOutcome.Again);
        var hard = _store.StartReview(cards[1].Id, now.AddMinutes(-9));
        _store.CompleteReview(hard.Id, now.AddMinutes(-1), ReviewOutcome.Hard);
        var good = _store.StartReview(cards[2].Id, now.AddMinutes(-8));
        _store.CompleteReview(good.Id, now, ReviewOutcome.Good);
        var easy = _store.StartReview(cards[3].Id, now.AddMinutes(-7));
        _store.CompleteReview(easy.Id, now, ReviewOutcome.Easy);
        var passed = _store.StartReview(cards[4].Id, now.AddMinutes(-6));
        _store.CompleteReview(passed.Id, now, ReviewOutcome.Passed);
        var noResult = _store.StartReview(cards[5].Id, now.AddMinutes(-5));
        _store.CompleteReview(noResult.Id, now, ReviewOutcome.NoResult);
        ExecuteSql("""
            UPDATE card_review_state
            SET due_at = $due_at
            WHERE card_id = $card_id;
            """,
            ("$due_at", SqlDate(now.AddDays(1))),
            ("$card_id", cards[6].Id));

        var statistics = _store.GetReviewStatistics(package.Id, now);

        Assert.AreEqual(
            new ReviewStatistics(
                Presented: 6,
                Again: 1,
                Hard: 1,
                Good: 1,
                Easy: 1,
                Passed: 1,
                NoResult: 1,
                CardsDue: 4,
                NextDueAt: now.AddMinutes(7),
                AverageReviewLevel: 3m / 7m),
            statistics);
    }

    [TestMethod]
    public void GetReviewStatistics_GlobalAggregatesPackagesAndAveragesCardLevels()
    {
        var now = Utc(2026, 10, 19, 10);
        var (firstPackage, firstCards) = CreatePackageData(cardCount: 2);
        var (secondPackage, secondCards) = CreatePackageData(cardCount: 2);
        _store.CreatePackage(firstPackage, firstCards, now.AddDays(-1));
        _store.CreatePackage(secondPackage, secondCards, now.AddDays(-2));

        var good = _store.StartReview(firstCards[0].Id, now.AddMinutes(-10));
        _store.CompleteReview(good.Id, now, ReviewOutcome.Good);
        ExecuteSql("""
            UPDATE card_review_state
            SET level = 5, due_at = $due_at, last_reviewed_at = $reviewed_at
            WHERE card_id = $card_id;
            """,
            ("$due_at", SqlDate(now.AddHours(2))),
            ("$reviewed_at", SqlDate(now.AddHours(-1))),
            ("$card_id", secondCards[0].Id));
        ExecuteSql("""
            UPDATE card_review_state
            SET level = 3, due_at = $due_at, last_reviewed_at = $reviewed_at
            WHERE card_id = $card_id;
            """,
            ("$due_at", SqlDate(now.AddHours(-1))),
            ("$reviewed_at", SqlDate(now.AddDays(-1))),
            ("$card_id", secondCards[1].Id));

        var globalStatistics = _store.GetReviewStatistics(null, now);
        var secondPackageStatistics = _store.GetReviewStatistics(secondPackage.Id, now);

        Assert.AreEqual(
            new ReviewStatistics(
                Presented: 1,
                Again: 0,
                Hard: 0,
                Good: 1,
                Easy: 0,
                Passed: 0,
                NoResult: 0,
                CardsDue: 2,
                NextDueAt: now.AddHours(1),
                AverageReviewLevel: 2.25m),
            globalStatistics);
        Assert.AreEqual(
            new ReviewStatistics(
                Presented: 0,
                Again: 0,
                Hard: 0,
                Good: 0,
                Easy: 0,
                Passed: 0,
                NoResult: 0,
                CardsDue: 1,
                NextDueAt: now.AddHours(2),
                AverageReviewLevel: 4m),
            secondPackageStatistics);
    }

    [TestMethod]
    public void GetReviewStatistics_EmptyStoreReturnsZeroCountsAndNoAverage()
    {
        var statistics = _store.GetReviewStatistics(null, Utc(2026, 10, 19, 10));

        Assert.AreEqual(
            new ReviewStatistics(0, 0, 0, 0, 0, 0, 0, 0, null, null),
            statistics);
    }

    [TestMethod]
    public void GetReviewStatistics_PersistsOnceAcrossReopenAndRepeatedCompletion()
    {
        var now = Utc(2026, 10, 19, 10);
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, now.AddDays(-1));
        var review = _store.StartReview(cards[0].Id, now.AddMinutes(-1));

        Assert.AreEqual(
            new ReviewStatistics(1, 0, 0, 0, 0, 0, 0, 1, null, 0m),
            _store.GetReviewStatistics(package.Id, now));

        _store.CompleteReview(review.Id, now, ReviewOutcome.Good);
        var reopenedDatabase = new LocalDatabase(_databaseFilePath);
        reopenedDatabase.Initialize();
        var reopenedStore = new LocalStore(reopenedDatabase);

        Assert.ThrowsExactly<LocalStorageException>(
            () => reopenedStore.CompleteReview(review.Id, now, ReviewOutcome.Good));
        Assert.AreEqual(
            new ReviewStatistics(1, 0, 0, 1, 0, 0, 0, 0, now.AddHours(1), 1m),
            reopenedStore.GetReviewStatistics(package.Id, now));
    }

    [TestMethod]
    public void GetReviewStatistics_ExcludesDeletedPackageAndItsEvents()
    {
        var now = Utc(2026, 10, 19, 10);
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, now.AddDays(-1));
        var review = _store.StartReview(cards[0].Id, now.AddMinutes(-1));
        _store.CompleteReview(review.Id, now, ReviewOutcome.Easy);

        Assert.IsTrue(_store.DeletePackage(package.Id));

        Assert.AreEqual(
            new ReviewStatistics(0, 0, 0, 0, 0, 0, 0, 0, null, null),
            _store.GetReviewStatistics(null, now));
        Assert.AreEqual(
            new ReviewStatistics(0, 0, 0, 0, 0, 0, 0, 0, null, null),
            _store.GetReviewStatistics(package.Id, now));
    }

    [TestMethod]
    public void GetReviewStatistics_ReflectsCardDeletionAndCascadedHistory()
    {
        var now = Utc(2026, 10, 19, 10);
        var (package, cards) = CreatePackageData(cardCount: 2);
        _store.CreatePackage(package, cards, now.AddDays(-1));
        var review = _store.StartReview(cards[0].Id, now.AddMinutes(-1));
        _store.CompleteReview(review.Id, now, ReviewOutcome.Good);

        Assert.AreEqual(
            new ReviewStatistics(1, 0, 0, 1, 0, 0, 0, 1, now.AddHours(1), 0.5m),
            _store.GetReviewStatistics(package.Id, now));

        ExecuteSql(
            "DELETE FROM cards WHERE id = $card_id;",
            ("$card_id", cards[0].Id));

        Assert.AreEqual(
            new ReviewStatistics(0, 0, 0, 0, 0, 0, 0, 1, null, 0m),
            _store.GetReviewStatistics(package.Id, now));
    }

    [TestMethod]
    public void GetReviewStatistics_RejectsBlankPackageId()
    {
        Assert.ThrowsExactly<ArgumentException>(
            () => _store.GetReviewStatistics("", Utc(2026, 10, 19, 10)));
        Assert.ThrowsExactly<ArgumentException>(
            () => _store.GetReviewStatistics("  ", Utc(2026, 10, 19, 10)));
    }

    [TestMethod]
    public void GetNextReviewCardId_UsesPackageEligibilityAndSkipsLastCardWhenPossible()
    {
        var (package, cards) = CreatePackageData(cardCount: 3);
        var (otherPackage, otherCards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        _store.CreatePackage(otherPackage, otherCards, Utc(2026, 10, 19, 9));
        ExecuteSql("""
            UPDATE card_review_state
            SET due_at = '2026-10-19T08:00:00.000Z',
                last_reviewed_at = '2026-10-19T07:00:00.000Z'
            WHERE card_id = $card_id;
            """, ("$card_id", otherCards[0].Id));
        ExecuteSql("""
            UPDATE card_review_state
            SET due_at = '2026-10-19T10:01:00.000Z',
                last_reviewed_at = '2026-10-19T10:00:00.000Z'
            WHERE card_id = $card_id;
            """, ("$card_id", cards[2].Id));

        var now = Utc(2026, 10, 19, 10);
        var expectedFirst = cards.Take(2).OrderBy(card => card.Id, StringComparer.Ordinal).First();
        var expectedSecond = cards.Take(2).Single(card => card.Id != expectedFirst.Id);

        Assert.AreEqual(expectedFirst.Id, _store.GetNextReviewCardId(package.Id, now));
        Assert.AreEqual(
            expectedSecond.Id,
            _store.GetNextReviewCardId(package.Id, now, expectedFirst.Id));
    }

    [TestMethod]
    public void GetNextReviewCardId_ExcludesPresentedCardsAndRechecksEligibility()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);
        var now = Utc(2026, 10, 19, 9);
        _store.CreatePackage(package, cards, now);
        var excluded = new HashSet<string>(StringComparer.Ordinal);

        var first = _store.GetNextReviewCardId(package.Id, now);
        Assert.IsNotNull(first);
        excluded.Add(first);
        var second = _store.GetNextReviewCardId(
            package.Id,
            now,
            excludedCardIds: excluded);
        Assert.IsNotNull(second);
        Assert.AreNotEqual(first, second);
        excluded.Add(second);

        ExecuteSql(
            """
            UPDATE card_review_state
            SET due_at = $due_at, last_reviewed_at = $last_reviewed_at
            WHERE card_id = $card_id;
            """,
            ("$due_at", SqlDate(now)),
            ("$last_reviewed_at", SqlDate(now.AddMinutes(-1))),
            ("$card_id", first));

        Assert.IsNull(_store.GetNextReviewCardId(
            package.Id,
            now,
            excludedCardIds: excluded));
    }

    [TestMethod]
    public void GetNextReviewCardId_RejectsBlankPackageId()
    {
        Assert.ThrowsExactly<ArgumentException>(
            () => _store.GetNextReviewCardId("", Utc(2026, 10, 19, 10)));
        Assert.ThrowsExactly<ArgumentException>(
            () => _store.GetNextReviewCardId("   ", Utc(2026, 10, 19, 10)));
    }

    [TestMethod]
    public void CompleteReview_AtomicallyPersistsResultAndReviewStateAcrossDatabaseReopen()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = _store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        var answeredAt = Utc(2026, 10, 19, 10, 1);
        var dueAt = answeredAt.AddHours(1);

        var completed = _store.CompleteReview(
            review.Id,
            answeredAt,
            ReviewOutcome.Good);

        Assert.AreEqual(ReviewOutcome.Good, completed.Outcome);
        Assert.AreEqual(answeredAt, completed.AnsweredAt);
        Assert.AreEqual(1, completed.LevelAfter);
        Assert.AreEqual(dueAt, completed.DueAtAfter);

        var reopenedDatabase = new LocalDatabase(_databaseFilePath);
        reopenedDatabase.Initialize();
        var reopenedStore = new LocalStore(reopenedDatabase);
        Assert.AreEqual(
            new CardReviewState(cards[0].Id, 1, dueAt, answeredAt),
            reopenedStore.GetReviewState(cards[0].Id));
        Assert.AreEqual(completed, reopenedStore.GetReviewEvents(package.Id).Single());
    }

    [TestMethod]
    public void CompleteReview_RollsBackEventWhenReviewStateUpdateFails()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = _store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        ExecuteSql("""
            CREATE TRIGGER reject_review_state_update
            BEFORE UPDATE ON card_review_state
            BEGIN
                SELECT RAISE(ABORT, 'test rollback');
            END;
            """);

        Assert.ThrowsExactly<LocalStorageException>(() =>
            _store.CompleteReview(
                review.Id,
                Utc(2026, 10, 19, 10, 1),
                ReviewOutcome.Good));

        Assert.AreEqual(
            new CardReviewState(cards[0].Id, 0, Utc(2026, 10, 19, 9), null),
            _store.GetReviewState(cards[0].Id));
        var storedEvent = _store.GetReviewEvents(package.Id).Single();
        Assert.IsNull(storedEvent.Outcome);
        Assert.IsNull(storedEvent.AnsweredAt);
        Assert.IsNull(storedEvent.LevelAfter);
        Assert.IsNull(storedEvent.DueAtAfter);
    }

    [TestMethod]
    public void CompleteReview_RollsBackReviewStateWhenEventFinalizationFails()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = _store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        ExecuteSql("""
            CREATE TRIGGER reject_review_event_update
            BEFORE UPDATE ON review_events
            BEGIN
                SELECT RAISE(ABORT, 'test rollback');
            END;
            """);

        Assert.ThrowsExactly<LocalStorageException>(() =>
            _store.CompleteReview(
                review.Id,
                Utc(2026, 10, 19, 10, 1),
                ReviewOutcome.Good));

        Assert.AreEqual(
            new CardReviewState(cards[0].Id, 0, Utc(2026, 10, 19, 9), null),
            _store.GetReviewState(cards[0].Id));
        var storedEvent = _store.GetReviewEvents(package.Id).Single();
        Assert.IsNull(storedEvent.Outcome);
        Assert.IsNull(storedEvent.AnsweredAt);
        Assert.IsNull(storedEvent.LevelAfter);
        Assert.IsNull(storedEvent.DueAtAfter);
    }

    [TestMethod]
    public void CompleteReview_RejectsRepeatedFinalizationAndUnknownEvents()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = _store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        var answeredAt = Utc(2026, 10, 19, 10, 1);
        _store.CompleteReview(review.Id, answeredAt, ReviewOutcome.Again);

        Assert.ThrowsExactly<LocalStorageException>(() =>
            _store.CompleteReview(review.Id, answeredAt, ReviewOutcome.Good));
        Assert.ThrowsExactly<LocalStorageException>(() =>
            _store.CompleteReview(Guid.NewGuid().ToString("D"), answeredAt, ReviewOutcome.Good));
        Assert.AreEqual(ReviewOutcome.Again, _store.GetReviewEvents(package.Id).Single().Outcome);
    }

    [TestMethod]
    public void CompleteReview_PassedAndNoResultPreserveReviewState()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var firstReview = _store.StartReview(cards[0].Id, Utc(2026, 10, 19, 9));
        var firstAnsweredAt = Utc(2026, 10, 19, 9, 30);
        _store.CompleteReview(firstReview.Id, firstAnsweredAt, ReviewOutcome.Good);
        var baseline = new CardReviewState(
            cards[0].Id,
            1,
            firstAnsweredAt.AddHours(1),
            firstAnsweredAt);

        var passed = _store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        var passedResult = _store.CompleteReview(
            passed.Id,
            Utc(2026, 10, 19, 10, 1),
            ReviewOutcome.Passed);
        Assert.AreEqual(baseline, _store.GetReviewState(cards[0].Id));
        Assert.AreEqual(baseline.Level, passedResult.LevelAfter);
        Assert.AreEqual(baseline.DueAt, passedResult.DueAtAfter);

        var noResult = _store.StartReview(cards[0].Id, Utc(2026, 10, 19, 11));
        var noResultEvent = _store.CompleteReview(
            noResult.Id,
            Utc(2026, 10, 19, 11, 1),
            ReviewOutcome.NoResult);
        Assert.AreEqual(baseline, _store.GetReviewState(cards[0].Id));
        Assert.AreEqual(baseline.Level, noResultEvent.LevelAfter);
        Assert.AreEqual(baseline.DueAt, noResultEvent.DueAtAfter);
        CollectionAssert.AreEqual(
            new[] { ReviewOutcome.Good, ReviewOutcome.Passed, ReviewOutcome.NoResult },
            _store.GetReviewEvents(package.Id).Select(item => item.Outcome!.Value).ToArray());
    }

    [TestMethod]
    public void CompleteReview_UsesEachAnswerTimeForItsOwnDueDate()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var first = _store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        var second = _store.StartReview(cards[1].Id, Utc(2026, 10, 19, 10, 1));
        var firstAnsweredAt = Utc(2026, 10, 19, 10, 5);
        var secondAnsweredAt = Utc(2026, 10, 19, 10, 9);

        var firstResult = _store.CompleteReview(
            first.Id,
            firstAnsweredAt,
            ReviewOutcome.Good);
        var secondResult = _store.CompleteReview(
            second.Id,
            secondAnsweredAt,
            ReviewOutcome.Easy);

        Assert.AreEqual(firstAnsweredAt, firstResult.AnsweredAt);
        Assert.AreEqual(firstAnsweredAt.AddHours(1), firstResult.DueAtAfter);
        Assert.AreEqual(secondAnsweredAt, secondResult.AnsweredAt);
        Assert.AreEqual(secondAnsweredAt.AddHours(4), secondResult.DueAtAfter);
    }

    [TestMethod]
    public void RecoverOpenReviews_FinalizesInterruptedEventsWithoutChangingReviewState()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var alreadyCompleted = _store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        _store.CompleteReview(
            alreadyCompleted.Id,
            Utc(2026, 10, 19, 10, 1),
            ReviewOutcome.Good);
        var openReview = _store.StartReview(cards[1].Id, Utc(2026, 10, 19, 11));
        var originalState = _store.GetReviewState(cards[1].Id);
        Assert.IsNotNull(originalState);
        var recoveredAt = new DateTimeOffset(
            2026, 10, 19, 14, 0, 0, TimeSpan.FromHours(2));
        var reopenedDatabase = new LocalDatabase(_databaseFilePath);
        reopenedDatabase.Initialize();
        var reopenedStore = new LocalStore(reopenedDatabase);

        var recoveredCount = reopenedStore.RecoverOpenReviews(recoveredAt);
        var recoveredAgainCount = reopenedStore.RecoverOpenReviews(recoveredAt.AddMinutes(1));

        Assert.AreEqual(1, recoveredCount);
        Assert.AreEqual(0, recoveredAgainCount);
        Assert.AreEqual(originalState, reopenedStore.GetReviewState(cards[1].Id));

        var events = reopenedStore.GetReviewEvents(package.Id);
        var recoveredEvent = events.Single(item => item.Id == openReview.Id);
        Assert.AreEqual(ReviewOutcome.NoResult, recoveredEvent.Outcome);
        Assert.AreEqual(recoveredAt.ToUniversalTime(), recoveredEvent.AnsweredAt);
        Assert.AreEqual(originalState!.Level, recoveredEvent.LevelAfter);
        Assert.AreEqual(originalState.DueAt, recoveredEvent.DueAtAfter);
        Assert.AreEqual(ReviewOutcome.Good, events.Single(item => item.Id == alreadyCompleted.Id).Outcome);
    }

    [TestMethod]
    public void MigrationFailure_RollsBackPartialSchemaAndPreservesExistingData()
    {
        var databasePath = Path.Combine(_testDirectory, "blocked-migration.db");
        using (var connection = OpenRawConnection(databasePath))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE cards (id TEXT PRIMARY KEY);
                INSERT INTO cards (id) VALUES ('preserved');
                """;
            command.ExecuteNonQuery();
        }

        var database = new LocalDatabase(databasePath);

        Assert.ThrowsExactly<LocalStorageException>(database.Initialize);

        using var verifiedConnection = OpenRawConnection(databasePath);
        Assert.AreEqual(0, ExecuteScalarInt32(verifiedConnection,
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'packages';"));
        Assert.AreEqual(1, ExecuteScalarInt32(verifiedConnection, "SELECT COUNT(*) FROM cards WHERE id = 'preserved';"));
        Assert.AreEqual(0, ExecuteScalarInt32(verifiedConnection, "PRAGMA user_version;"));
    }

    [TestMethod]
    public void Initialize_RejectsNewerSchemaVersionWithoutChangingDatabase()
    {
        var databasePath = Path.Combine(_testDirectory, "newer-schema.db");
        using (var connection = OpenRawConnection(databasePath))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE preserve_me (value TEXT NOT NULL);
                INSERT INTO preserve_me (value) VALUES ('existing');
                PRAGMA user_version = 99;
                """;
            command.ExecuteNonQuery();
        }

        var exception = Assert.ThrowsExactly<LocalStorageException>(
            () => new LocalDatabase(databasePath).Initialize());

        StringAssert.Contains(exception.Message, "version de schéma plus récente");
        using var verifiedConnection = OpenRawConnection(databasePath);
        Assert.AreEqual(99, ExecuteScalarInt32(verifiedConnection, "PRAGMA user_version;"));
        Assert.AreEqual(1, ExecuteScalarInt32(verifiedConnection, "SELECT COUNT(*) FROM preserve_me;"));
        Assert.AreEqual(0, ExecuteScalarInt32(verifiedConnection,
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'packages';"));
    }

    [TestMethod]
    public void Initialize_FailureToCreateDatabaseDirectoryIsReportedExplicitly()
    {
        var blockerPath = Path.Combine(_testDirectory, "not-a-directory");
        File.WriteAllText(blockerPath, "occupied");
        var inaccessiblePath = Path.Combine(blockerPath, "database.db");

        var exception = Assert.ThrowsExactly<LocalStorageException>(
            () => new LocalDatabase(inaccessiblePath).Initialize());

        StringAssert.Contains(exception.Message, "base locale n’a pas pu être initialisée");
        Assert.IsNotNull(exception.InnerException);
        Assert.IsFalse(File.Exists(inaccessiblePath));
    }

    [TestMethod]
    public void Initialize_IsIdempotentAndKeepsExistingSettingsAndPackageData()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        _store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var settings = AppSettings.Default with
        {
            ActivePackageId = package.Id,
            IntervalSeconds = 1200,
            AssistantEnabled = true,
            UiLanguage = "en"
        };
        _store.SaveSettings(settings);

        var reopenedDatabase = new LocalDatabase(_databaseFilePath);
        reopenedDatabase.Initialize();
        var reopenedStore = new LocalStore(reopenedDatabase);

        Assert.AreEqual(settings, reopenedStore.GetSettings());
        Assert.AreEqual(package, reopenedStore.GetPackage(package.Id));
        Assert.AreEqual(cards[0].Question, reopenedStore.GetCards(package.Id).Single().Question);
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
    }

    [TestMethod]
    public void Initialize_ReportsCorruptDatabaseWithoutReplacingItsContents()
    {
        var corruptPath = Path.Combine(_testDirectory, "corrupt.db");
        var originalContent = System.Text.Encoding.UTF8.GetBytes("not a SQLite database");
        File.WriteAllBytes(corruptPath, originalContent);

        Assert.ThrowsExactly<LocalStorageException>(
            () => new LocalDatabase(corruptPath).Initialize());

        CollectionAssert.AreEqual(originalContent, File.ReadAllBytes(corruptPath));
    }

    private (PackageRecord Package, IReadOnlyList<CardRecord> Cards) CreatePackageData(int cardCount)
    {
        var now = Utc(2026, 10, 19, 8);
        var package = new PackageRecord(Guid.NewGuid().ToString("D"), "Réseaux", now, now);
        var cards = Enumerable.Range(0, cardCount)
            .Select(position => CreateCard(package.Id, position))
            .ToArray();
        return (package, cards);
    }

    private static CardRecord CreateCard(string packageId, int position)
    {
        var tags = position switch
        {
            0 => new[] { "first", "second" },
            1 => new[] { "last" },
            _ => Array.Empty<string>()
        };
        return new CardRecord(
            Guid.NewGuid().ToString("D"),
            packageId,
            position,
            $"Question {position}",
            $"Answer {position}",
            position == 0 ? "An explanation" : null,
            "fr",
            Utc(2026, 10, 19, 8),
            tags);
    }

    private void ExecuteSql(string sql, params (string Name, object? Value)[] parameters)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameters(command, parameters);
        command.ExecuteNonQuery();
    }

    private int QueryInt32(string sql, params (string Name, object? Value)[] parameters)
    {
        using var connection = _database.OpenConnection();
        return ExecuteScalarInt32(connection, sql, parameters);
    }

    private List<string> QueryStrings(string sql)
    {
        return QueryStrings(sql, 0);
    }

    private List<string> QueryStrings(string sql, int columnIndex)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var values = new List<string>();
        while (reader.Read())
        {
            values.Add(reader.GetString(columnIndex));
        }

        return values;
    }

    private static int ExecuteScalarInt32(
        SqliteConnection connection,
        string sql,
        params (string Name, object? Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameters(command, parameters);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static void AddParameters(
        SqliteCommand command,
        IEnumerable<(string Name, object? Value)> parameters)
    {
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }
    }

    private static SqliteConnection OpenRawConnection(string databasePath)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString());
        connection.Open();
        return connection;
    }

    private static DateTimeOffset Utc(
        int year,
        int month,
        int day,
        int hour,
        int minute = 0)
    {
        return new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero);
    }

    private static string SqlDate(DateTimeOffset value)
    {
        return value.UtcDateTime.ToString(
            "yyyy-MM-dd'T'HH:mm:ss.fff'Z'",
            CultureInfo.InvariantCulture);
    }
}
