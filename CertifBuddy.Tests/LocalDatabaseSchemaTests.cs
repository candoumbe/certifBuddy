using System.Text.RegularExpressions;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;
using Microsoft.Data.Sqlite;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class LocalDatabaseSchemaTests : LocalStoreTestBase
{
    [TestMethod]
    public void Initialize_CreatesDatabaseSchemaIndexesAndDefaultSettings()
    {
        Assert.IsTrue(File.Exists(DatabaseFilePath));

        var tables = QueryStrings("""
            SELECT name FROM sqlite_master
            WHERE type = 'table' AND name NOT LIKE 'sqlite_%'
            ORDER BY name;
            """);
        CollectionAssert.AreEqual(
            new[]
            {
                "app_settings",
                "card_choices",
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
                "ix_cards_package_active_position",
                "ix_cards_package_position",
                "ix_cards_package_uid",
                "ix_packages_library_source",
                "ix_review_events_card_shown"
            },
            QueryStrings("""
                SELECT name FROM sqlite_master WHERE type = 'index' AND name LIKE 'ix_%'
                ORDER BY name;
                """).ToArray());
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
        Assert.AreEqual(AppSettings.Default, Store.GetSettings());
        Assert.AreEqual(1L, Store.GetSettings().QuestionsPerSeries);
        Assert.IsFalse(Store.GetSettings().AutoHideCompanionAfterSeries);
        Assert.AreEqual(ManualReviewMode.OneQuestion, Store.GetSettings().ClickReviewMode);
        var expectedColumns = new Dictionary<string, string[]>
        {
            ["packages"] = ["id", "name", "created_at", "updated_at", "library_source", "language"],
            ["cards"] = ["id", "package_id", "position", "question", "answer", "explanation", "language", "created_at", "type", "image_data", "answer_image_data", "deck_content", "uid", "is_active"],
            ["card_tags"] = ["card_id", "tag", "position"],
            ["card_choices"] = ["card_id", "position", "text", "is_correct"],
            ["card_review_state"] = ["card_id", "level", "due_at", "last_reviewed_at"],
            ["review_events"] = ["id", "card_id", "shown_at", "answered_at", "outcome", "level_before", "level_after", "due_at_before", "due_at_after"],
            ["app_settings"] = ["id", "active_package_id", "interval_seconds", "assistant_enabled", "ui_language", "monitor_device_id", "position_x", "position_y", "questions_per_series", "avatar_preset_id", "companion_wandering_enabled", "use_fixed_schedule", "daily_review_slots", "pause_during_teams_meetings", "review_snooze_minutes", "review_package_ids", "launch_at_startup", "ui_theme", "review_package_percentages", "avatar_size_percent", "bubble_size_percent", "auto_hide_companion_after_series", "manual_review_mode"]
        };
        foreach (var (tableName, columns) in expectedColumns)
        {
            CollectionAssert.AreEqual(
                columns,
                QueryStrings($"PRAGMA table_info({tableName});", columnIndex: 1).ToArray());
        }
    }

    [TestMethod]
    public void Initialize_MigratesVersionTwentyFiveWithoutChangingLocalIdsOrHistory()
    {
        var (package, cards) = CreatePackageData(1);
        var card = cards[0] with
        {
            DeckContent = new DeckCardV2(cards[0].Uid, null, cards[0].Question, cards[0].Answer, [], cards[0].Tags)
        };
        Store.CreatePackage(package, [card], package.CreatedAt, "bundled-source");
        ExecuteSql("UPDATE cards SET deck_content = $content;",
            ("$content", System.Text.Json.JsonSerializer.Serialize(card.DeckContent)));
        Store.SaveSettings(Store.GetSettings() with { ActivePackageId = package.Id });
        var review = Store.StartReview(cards[0].Id, Utc(2026, 11, 16, 9));
        Store.CompleteReview(review.Id, Utc(2026, 11, 16, 9, 1), ReviewOutcome.Good);
        var settings = Store.GetSettings();
        var state = Store.GetReviewState(cards[0].Id);
        var events = Store.GetReviewEvents(package.Id).ToArray();
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN manual_review_mode;
            ALTER TABLE app_settings ADD COLUMN click_starts_series INTEGER NOT NULL
                DEFAULT 0 CHECK (click_starts_series IN (0, 1));
            """);
        ExecuteSql("PRAGMA user_version = 25;");

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();
        var migrated = new LocalStore(database);
        var upperUid = package.Id.ToUpperInvariant();
        Assert.AreEqual(package.Id, migrated.GetPackage(upperUid)!.Id);
        Assert.AreEqual(cards[0].Id, migrated.GetCards(upperUid).Single().Id);
        Assert.AreEqual(settings, migrated.GetSettings());
        Assert.AreEqual(state, migrated.GetReviewState(cards[0].Id));
        CollectionAssert.AreEqual(events, migrated.GetReviewEvents(upperUid).ToArray());
        Assert.AreEqual(package.Id, migrated.GetLibraryPackageLinks()["bundled-source"]);
        var exported = DeckContentFactory.FromRecords(package, migrated.GetCards(upperUid));
        var imported = ImportedPackage.FromDeckV2(BdeckSerializer.Read(BdeckSerializer.Write(exported)))
            .CreateRecords(package.Name, Utc(2026, 11, 16, 10));
        Assert.AreEqual(new DeckImportChangeSummary(0, 0, 0), migrated.PreviewDeckImport(imported));
        migrated.ApplyDeckImport(imported);
        Assert.AreEqual(card.Id, migrated.GetCards(upperUid).Single().Id);
        CollectionAssert.AreEqual(events, migrated.GetReviewEvents(upperUid).ToArray());
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM pragma_foreign_key_check;"));
        Assert.ThrowsExactly<SqliteException>(() => ExecuteSql("""
            INSERT INTO packages (id, name, created_at, updated_at)
            SELECT upper(id), name, created_at, updated_at FROM packages;
            """));
        Assert.ThrowsExactly<SqliteException>(() => ExecuteSql("""
            INSERT INTO cards (id, uid, package_id, position, question, answer, created_at)
            SELECT $id, upper(uid), package_id, 1, question, answer, created_at FROM cards;
            """, ("$id", Guid.NewGuid().ToString("D"))));
    }

    [TestMethod]
    public void Initialize_MigratesAnExistingVersionZeroDatabaseToCurrentSchema()
    {
        var existingDatabasePath = Path.Combine(TestDirectory, "version-zero.db");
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
            7,
            ExecuteScalarInt32(
                migratedConnection,
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%';"));
        Assert.AreEqual(AppSettings.Default, new LocalStore(database).GetSettings());
    }

    [TestMethod]
    public void Initialize_MigratesVersionTwentyAddingAnUnlinkedLibrarySource()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        ExecuteSql("""
            DROP INDEX ix_packages_library_source;
            ALTER TABLE packages DROP COLUMN library_source;
            PRAGMA user_version = 20;
            """);

        var migratedDatabase = new LocalDatabase(DatabaseFilePath);
        migratedDatabase.Initialize();
        var migratedStore = new LocalStore(migratedDatabase);

        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
        Assert.AreEqual(package.Name, migratedStore.GetPackage(package.Id)!.Name);
        Assert.IsEmpty(migratedStore.GetLibraryPackageLinks());
        Assert.AreEqual(1, QueryInt32(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'index' AND name = 'ix_packages_library_source';"));
    }

    [TestMethod]
    public void Initialize_MigratesVersionTwentyOneWithAutoHideDisabledByDefault()
    {
        Store.SaveSettings(Store.GetSettings() with { UiLanguage = "en" });
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN auto_hide_companion_after_series;
            PRAGMA user_version = 21;
            """);

        var migratedDatabase = new LocalDatabase(DatabaseFilePath);
        migratedDatabase.Initialize();
        var migratedSettings = new LocalStore(migratedDatabase).GetSettings();

        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
        Assert.IsFalse(migratedSettings.AutoHideCompanionAfterSeries);
        Assert.AreEqual(ManualReviewMode.OneQuestion, migratedSettings.ClickReviewMode);
        Assert.AreEqual("en", migratedSettings.UiLanguage);
    }

    [TestMethod]
    public void Initialize_MigratesVersionTwentyTwoWithSingleQuestionClickMode()
    {
        Store.SaveSettings(Store.GetSettings() with
        {
            UiLanguage = "en",
            AutoHideCompanionAfterSeries = true
        });
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN manual_review_mode;
            PRAGMA user_version = 22;
            """);

        var migratedDatabase = new LocalDatabase(DatabaseFilePath);
        migratedDatabase.Initialize();
        var migratedStore = new LocalStore(migratedDatabase);
        var migratedSettings = migratedStore.GetSettings();

        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
        Assert.AreEqual(ManualReviewMode.OneQuestion, migratedSettings.ClickReviewMode);
        Assert.IsTrue(migratedSettings.AutoHideCompanionAfterSeries);
        Assert.AreEqual("en", migratedSettings.UiLanguage);
    }

    [TestMethod]
    [DataRow(0, ManualReviewMode.OneQuestion)]
    [DataRow(1, ManualReviewMode.Series)]
    public void Initialize_MigratesVersionTwentySixClickMode(int oldMode, ManualReviewMode expectedMode)
    {
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN manual_review_mode;
            ALTER TABLE app_settings ADD COLUMN click_starts_series INTEGER NOT NULL
                DEFAULT 0 CHECK (click_starts_series IN (0, 1));
            UPDATE app_settings SET click_starts_series = $click_starts_series;
            PRAGMA user_version = 26;
            """,
            ("$click_starts_series", oldMode));

        var migratedDatabase = new LocalDatabase(DatabaseFilePath);
        migratedDatabase.Initialize();

        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
        Assert.AreEqual(expectedMode, new LocalStore(migratedDatabase).GetSettings().ClickReviewMode);
    }

    [TestMethod]
    public void Initialize_MigratesVersionFifteenPreservingCardRelationsAndReviewHistory()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var card = Store.GetCards(package.Id).Single();
        Store.UpdateCard(
            card.Id,
            new CardContent("Question", "", null, null, ["migration", "kept"])
            {
                Type = CardType.Qcm,
                Choices =
                [
                    new CardChoice("Correct", true),
                    new CardChoice("Incorrect", false)
                ]
            });
        var shownAt = Utc(2026, 10, 20, 10);
        var review = Store.StartReview(card.Id, shownAt);
        Store.CompleteReview(review.Id, shownAt.AddMinutes(1), ReviewOutcome.Good);
        var originalState = Store.GetReviewState(card.Id);
        var originalEvents = Store.GetReviewEvents(package.Id);
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN review_package_percentages;
            ALTER TABLE app_settings DROP COLUMN avatar_size_percent;
            ALTER TABLE app_settings DROP COLUMN bubble_size_percent;
            PRAGMA user_version = 15;
            """);

        var migratedDatabase = new LocalDatabase(DatabaseFilePath);
        migratedDatabase.Initialize();
        var migratedStore = new LocalStore(migratedDatabase);
        var migratedCard = migratedStore.GetCards(package.Id).Single();

        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
        Assert.AreEqual("Question", migratedCard.Question);
        Assert.AreEqual(CardType.Qcm, migratedCard.Type);
        CollectionAssert.AreEqual(
            new[] { new CardChoice("Correct", true), new CardChoice("Incorrect", false) },
            migratedCard.Choices.ToArray());
        CollectionAssert.AreEqual(new[] { "migration", "kept" }, migratedCard.Tags.ToArray());
        Assert.AreEqual(originalState, migratedStore.GetReviewState(card.Id));
        CollectionAssert.AreEqual(originalEvents.ToArray(),
            migratedStore.GetReviewEvents(package.Id).ToArray());
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM pragma_foreign_key_check;"));

        var imageOnly = migratedStore.CreateCard(
            package.Id,
            new CardContent("", "Answer", null, null, [])
            {
                ImageData = CardImageTestData.Png,
                AnswerImageData = CardImageTestData.Png
            },
            Utc(2026, 10, 21, 10));
        Assert.AreEqual(string.Empty, imageOnly.Question);
        CollectionAssert.AreEqual(CardImageTestData.Png, imageOnly.AnswerImageData);
    }

    [TestMethod]
    public void Initialize_MigratesVersionEighteenReviewLevelsWithoutAnUpperBound()
    {
        var (package, cards) = CreatePackageData(1);
        Store.CreatePackage(package, cards, package.CreatedAt);
        Store.UpdateCard(cards[0].Id,
            new CardContent(cards[0].Question, cards[0].Answer, null, null, []), 4);
        var review = Store.StartReview(cards[0].Id, Utc(2026, 10, 20, 10));
        Store.CompleteReview(review.Id, Utc(2026, 10, 20, 10, 1), ReviewOutcome.Good);
        var originalState = Store.GetReviewState(cards[0].Id);
        var originalEvents = Store.GetReviewEvents(package.Id).ToArray();

        ExecuteSql("""
            DROP INDEX ix_card_review_state_due_at;
            ALTER TABLE card_review_state RENAME TO card_review_state_before_test;
            CREATE TABLE card_review_state (
                card_id TEXT PRIMARY KEY NOT NULL REFERENCES cards(id) ON DELETE CASCADE,
                level INTEGER NOT NULL CHECK (level BETWEEN 0 AND 5),
                due_at TEXT NOT NULL,
                last_reviewed_at TEXT
            );
            INSERT INTO card_review_state SELECT * FROM card_review_state_before_test;
            DROP TABLE card_review_state_before_test;
            CREATE INDEX ix_card_review_state_due_at ON card_review_state(due_at);

            DROP INDEX ix_review_events_card_shown;
            ALTER TABLE review_events RENAME TO review_events_before_test;
            CREATE TABLE review_events (
                id TEXT PRIMARY KEY NOT NULL,
                card_id TEXT NOT NULL REFERENCES cards(id) ON DELETE CASCADE,
                shown_at TEXT NOT NULL,
                answered_at TEXT,
                outcome TEXT CHECK (
                    outcome IS NULL OR outcome IN (
                        'again', 'hard', 'good', 'easy', 'passed', 'no_result'
                    )
                ),
                level_before INTEGER NOT NULL CHECK (level_before BETWEEN 0 AND 5),
                level_after INTEGER CHECK (level_after BETWEEN 0 AND 5),
                due_at_before TEXT NOT NULL,
                due_at_after TEXT,
                CHECK (
                    (outcome IS NULL AND answered_at IS NULL
                        AND level_after IS NULL AND due_at_after IS NULL)
                    OR
                    (outcome IS NOT NULL AND answered_at IS NOT NULL
                        AND level_after IS NOT NULL AND due_at_after IS NOT NULL)
                )
            );
            INSERT INTO review_events SELECT * FROM review_events_before_test;
            DROP TABLE review_events_before_test;
            CREATE INDEX ix_review_events_card_shown ON review_events(card_id, shown_at);
            ALTER TABLE app_settings DROP COLUMN avatar_size_percent;
            ALTER TABLE app_settings DROP COLUMN bubble_size_percent;
            PRAGMA user_version = 18;
            """);

        var migratedDatabase = new LocalDatabase(DatabaseFilePath);
        migratedDatabase.Initialize();
        var migratedStore = new LocalStore(migratedDatabase);

        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
        Assert.AreEqual(originalState, migratedStore.GetReviewState(cards[0].Id));
        CollectionAssert.AreEqual(originalEvents, migratedStore.GetReviewEvents(package.Id).ToArray());
        var nextReview = migratedStore.StartReview(cards[0].Id, Utc(2026, 10, 21, 10));
        migratedStore.CompleteReview(nextReview.Id, Utc(2026, 10, 21, 10, 1), ReviewOutcome.Good);
        Assert.AreEqual(6, migratedStore.GetReviewState(cards[0].Id)!.Level);
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM pragma_foreign_key_check;"));
    }

    [TestMethod]
    public void Initialize_MigratesVersionOneSettingsAndPreservesExistingPackageData()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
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
        Store.SaveSettings(settings);
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN review_package_ids;
            ALTER TABLE app_settings DROP COLUMN review_snooze_minutes;
            ALTER TABLE app_settings DROP COLUMN pause_during_teams_meetings;
            ALTER TABLE app_settings DROP COLUMN daily_review_slots;
            ALTER TABLE app_settings DROP COLUMN use_fixed_schedule;
            ALTER TABLE app_settings DROP COLUMN companion_wandering_enabled;
            ALTER TABLE app_settings DROP COLUMN avatar_preset_id;
            ALTER TABLE app_settings DROP COLUMN questions_per_series;
            PRAGMA user_version = 1;
            """);

        var migratedDatabase = new LocalDatabase(DatabaseFilePath);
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
        Store.SaveSettings(settings);
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN review_package_ids;
            ALTER TABLE app_settings DROP COLUMN review_snooze_minutes;
            ALTER TABLE app_settings DROP COLUMN pause_during_teams_meetings;
            ALTER TABLE app_settings DROP COLUMN daily_review_slots;
            ALTER TABLE app_settings DROP COLUMN use_fixed_schedule;
            ALTER TABLE app_settings DROP COLUMN companion_wandering_enabled;
            ALTER TABLE app_settings DROP COLUMN avatar_preset_id;
            PRAGMA user_version = 2;
            """);

        var migratedDatabase = new LocalDatabase(DatabaseFilePath);
        migratedDatabase.Initialize();
        var migratedSettings = new LocalStore(migratedDatabase).GetSettings();

        Assert.AreEqual(
            settings with { AvatarPresetId = AvatarStoryboard.OwlPresetId },
            migratedSettings);
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
    }

    [TestMethod]
    public void Initialize_MigratesVersionThreeSettingsAndDefaultsCompanionWanderingToDisabled()
    {
        var settings = AppSettings.Default with
        {
            UiLanguage = "en",
            IntervalSeconds = 1200,
            QuestionsPerSeries = 5,
            CompanionWanderingEnabled = true
        };
        Store.SaveSettings(settings);
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN review_package_ids;
            ALTER TABLE app_settings DROP COLUMN review_snooze_minutes;
            ALTER TABLE app_settings DROP COLUMN pause_during_teams_meetings;
            ALTER TABLE app_settings DROP COLUMN daily_review_slots;
            ALTER TABLE app_settings DROP COLUMN use_fixed_schedule;
            ALTER TABLE app_settings DROP COLUMN companion_wandering_enabled;
            PRAGMA user_version = 3;
            """);

        var migratedDatabase = new LocalDatabase(DatabaseFilePath);
        migratedDatabase.Initialize();
        var migratedSettings = new LocalStore(migratedDatabase).GetSettings();

        Assert.AreEqual(settings with { CompanionWanderingEnabled = false }, migratedSettings);
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
    }

    [TestMethod]
    public void Initialize_MigratesVersionFourWithoutChangingIntervalSettings()
    {
        var settings = AppSettings.Default with { IntervalSeconds = 1200, QuestionsPerSeries = 7 };
        Store.SaveSettings(settings);
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN review_package_ids;
            ALTER TABLE app_settings DROP COLUMN review_snooze_minutes;
            ALTER TABLE app_settings DROP COLUMN pause_during_teams_meetings;
            ALTER TABLE app_settings DROP COLUMN daily_review_slots;
            ALTER TABLE app_settings DROP COLUMN use_fixed_schedule;
            PRAGMA user_version = 4;
            """);

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();

        Assert.AreEqual(settings, new LocalStore(database).GetSettings());
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
    }

    [TestMethod]
    public void Initialize_MigratesVersionFiveAndEnablesTeamsPauseWithoutChangingPreferences()
    {
        var settings = AppSettings.Default with { UiLanguage = "en", IntervalSeconds = 1200 };
        Store.SaveSettings(settings);
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN review_package_ids;
            ALTER TABLE app_settings DROP COLUMN review_snooze_minutes;
            ALTER TABLE app_settings DROP COLUMN pause_during_teams_meetings;
            PRAGMA user_version = 5;
            """);

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();
        database.Initialize();

        var migrated = new LocalStore(database).GetSettings();
        Assert.IsTrue(migrated.PauseDuringTeamsMeetings);
        Assert.AreEqual(settings, migrated);
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("UPDATE app_settings SET pause_during_teams_meetings = 2;"));
    }

    [TestMethod]
    public void Initialize_MigratesVersionSixWithDefaultReviewSnoozeAndPreservesOtherPreferences()
    {
        var settings = AppSettings.Default with
        {
            UiLanguage = "en",
            IntervalSeconds = 1200,
            PauseDuringTeamsMeetings = false
        };
        Store.SaveSettings(settings);
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN review_package_ids;
            ALTER TABLE app_settings DROP COLUMN review_snooze_minutes;
            PRAGMA user_version = 6;
            """);

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();

        var migrated = new LocalStore(database).GetSettings();
        Assert.AreEqual(settings, migrated);
        Assert.AreEqual(5, migrated.ReviewSnoozeMinutes);
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("UPDATE app_settings SET review_snooze_minutes = 0;"));
    }

    [TestMethod]
    public void Initialize_MigratesVersionEightToIntervalWithoutBusinessMaximum()
    {
        ExecuteSql("""
            DROP TRIGGER prevent_app_settings_deletion;
            DROP TABLE app_settings;
            CREATE TABLE app_settings (
                id INTEGER PRIMARY KEY CHECK (id = 1),
                active_package_id TEXT REFERENCES packages(id) ON DELETE SET NULL,
                interval_seconds INTEGER NOT NULL DEFAULT 600
                    CHECK (interval_seconds BETWEEN 60 AND 7200),
                assistant_enabled INTEGER NOT NULL DEFAULT 0 CHECK (assistant_enabled IN (0, 1)),
                ui_language TEXT NOT NULL DEFAULT 'fr' CHECK (ui_language IN ('fr', 'en')),
                monitor_device_id TEXT,
                position_x REAL,
                position_y REAL,
                questions_per_series INTEGER NOT NULL DEFAULT 1,
                avatar_preset_id TEXT NOT NULL DEFAULT 'preset-owl',
                companion_wandering_enabled INTEGER NOT NULL DEFAULT 0,
                use_fixed_schedule INTEGER NOT NULL DEFAULT 0,
                daily_review_slots TEXT,
                pause_during_teams_meetings INTEGER NOT NULL DEFAULT 1,
                review_snooze_minutes INTEGER NOT NULL DEFAULT 5,
                review_package_ids TEXT
            );
            INSERT INTO app_settings (
                id, interval_seconds, ui_language, monitor_device_id, position_x, position_y,
                questions_per_series, avatar_preset_id, companion_wandering_enabled,
                pause_during_teams_meetings, review_snooze_minutes
            ) VALUES (1, 7200, 'en', 'monitor-1', 0.25, 0.75, 9, 'preset-fox', 1, 0, 15);
            CREATE TRIGGER prevent_app_settings_deletion
            BEFORE DELETE ON app_settings
            BEGIN
                SELECT RAISE(ABORT, 'app_settings is a required singleton row');
            END;
            PRAGMA user_version = 8;
            """);
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("UPDATE app_settings SET interval_seconds = 7260;"));

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();
        var store = new LocalStore(database);

        var expected = AppSettings.Default with
        {
            IntervalSeconds = 7200,
            UiLanguage = "en",
            MonitorDeviceId = "monitor-1",
            PositionX = 0.25,
            PositionY = 0.75,
            QuestionsPerSeries = 9,
            AvatarPresetId = AvatarStoryboard.FoxPresetId,
            CompanionWanderingEnabled = true,
            PauseDuringTeamsMeetings = false,
            ReviewSnoozeMinutes = 15
        };
        Assert.AreEqual(expected, store.GetSettings());
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));

        store.SaveSettings(expected with { IntervalSeconds = 600 * 60 });
        Assert.AreEqual(36_000, store.GetSettings().IntervalSeconds);
        Assert.ThrowsExactly<SqliteException>(() => ExecuteSql("DELETE FROM app_settings;"));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("UPDATE app_settings SET interval_seconds = 59;"));
    }

    [TestMethod]
    public void Initialize_MigratesVersionNineAndEnablesLaunchAtStartupWithoutChangingPreferences()
    {
        var settings = AppSettings.Default with
        {
            UiLanguage = "en",
            IntervalSeconds = 1200,
            PauseDuringTeamsMeetings = false,
            ReviewSnoozeMinutes = 15
        };
        Store.SaveSettings(settings);
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN ui_theme;
            ALTER TABLE app_settings DROP COLUMN launch_at_startup;
            ALTER TABLE app_settings DROP COLUMN review_package_percentages;
            PRAGMA user_version = 9;
            """);

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();

        var migrated = new LocalStore(database).GetSettings();
        Assert.IsTrue(migrated.LaunchAtStartup);
        Assert.AreEqual(settings, migrated);
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("UPDATE app_settings SET launch_at_startup = 2;"));
    }

    [TestMethod]
    public void Initialize_MigratesVersionTenAndFollowsTheSystemThemeWithoutChangingPreferences()
    {
        var settings = AppSettings.Default with
        {
            UiLanguage = "en",
            IntervalSeconds = 1200,
            LaunchAtStartup = false,
            ReviewSnoozeMinutes = 15
        };
        Store.SaveSettings(settings);
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN ui_theme;
            ALTER TABLE app_settings DROP COLUMN review_package_percentages;
            PRAGMA user_version = 10;
            """);

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();

        var migrated = new LocalStore(database).GetSettings();
        Assert.AreEqual(ThemePreference.System, migrated.UiTheme);
        Assert.AreEqual(settings, migrated);
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("UPDATE app_settings SET ui_theme = 'blue';"));
    }

    [TestMethod]
    [DataRow(11, "'preset-owl', 'preset-fox', 'preset-axolotl'", "preset-sun")]
    [DataRow(12, "'preset-owl', 'preset-fox', 'preset-axolotl', 'preset-sun'", "preset-panda")]
    [DataRow(13, "'preset-owl', 'preset-fox', 'preset-axolotl', 'preset-sun', 'preset-cat', 'preset-dog', 'preset-panda'", "preset-gibbon")]
    public void Initialize_MigratesAvatarPresetConstraintToAcceptNewPresetsWithoutChangingPreferences(
        int fromVersion,
        string formerlyAllowedPresets,
        string newPresetId)
    {
        ExecuteSql($$"""
            DROP TRIGGER prevent_app_settings_deletion;
            DROP TABLE app_settings;
            CREATE TABLE app_settings (
                id INTEGER PRIMARY KEY CHECK (id = 1),
                active_package_id TEXT REFERENCES packages(id) ON DELETE SET NULL,
                interval_seconds INTEGER NOT NULL DEFAULT 600,
                assistant_enabled INTEGER NOT NULL DEFAULT 0,
                ui_language TEXT NOT NULL DEFAULT 'fr',
                monitor_device_id TEXT,
                position_x REAL,
                position_y REAL,
                questions_per_series INTEGER NOT NULL DEFAULT 1,
                avatar_preset_id TEXT NOT NULL DEFAULT 'preset-owl'
                    CHECK (avatar_preset_id IN ({{formerlyAllowedPresets}})),
                companion_wandering_enabled INTEGER NOT NULL DEFAULT 0,
                use_fixed_schedule INTEGER NOT NULL DEFAULT 0,
                daily_review_slots TEXT,
                pause_during_teams_meetings INTEGER NOT NULL DEFAULT 1,
                review_snooze_minutes INTEGER NOT NULL DEFAULT 5,
                review_package_ids TEXT,
                launch_at_startup INTEGER NOT NULL DEFAULT 1,
                ui_theme TEXT NOT NULL DEFAULT 'system'
            );
            INSERT INTO app_settings (
                id, interval_seconds, ui_language, avatar_preset_id, review_snooze_minutes,
                launch_at_startup, ui_theme
            ) VALUES (1, 1200, 'en', 'preset-axolotl', 15, 0, 'dark');
            CREATE TRIGGER prevent_app_settings_deletion
            BEFORE DELETE ON app_settings
            BEGIN
                SELECT RAISE(ABORT, 'app_settings is a required singleton row');
            END;
            PRAGMA user_version = {{fromVersion}};
            """);
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql($"UPDATE app_settings SET avatar_preset_id = '{newPresetId}';"));

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();
        var store = new LocalStore(database);

        var expected = AppSettings.Default with
        {
            IntervalSeconds = 1200,
            UiLanguage = "en",
            AvatarPresetId = AvatarStoryboard.AxolotlPresetId,
            ReviewSnoozeMinutes = 15,
            LaunchAtStartup = false,
            UiTheme = ThemePreference.Dark
        };
        Assert.AreEqual(expected, store.GetSettings());
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));

        foreach (var presetId in AvatarStoryboard.PresetIds)
        {
            store.SaveSettings(expected with { AvatarPresetId = presetId });
            Assert.AreEqual(presetId, store.GetSettings().AvatarPresetId);
        }

        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("UPDATE app_settings SET avatar_preset_id = 'preset-unknown';"));
        Assert.ThrowsExactly<SqliteException>(() => ExecuteSql("DELETE FROM app_settings;"));
    }

    [TestMethod]
    public void Initialize_MigratesSchema27AvatarConstraintToAcceptTheChameleonWithoutChangingPreferences()
    {
        var settings = AppSettings.Default with
        {
            UiLanguage = "en",
            IntervalSeconds = 1200,
            AvatarPresetId = AvatarStoryboard.GibbonPresetId,
            AvatarSizePercent = 150,
            BubbleSizePercent = 80,
            AutoHideCompanionAfterSeries = true,
            ClickReviewMode = ManualReviewMode.Infinite
        };
        Store.SaveSettings(settings);

        // Rebuild the current table without the chameleon to reproduce a schema-27 database.
        var definition = QueryStrings("SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'app_settings';").Single();
        var former = definition.Replace(", 'preset-chameleon'", string.Empty, StringComparison.Ordinal);
        Assert.AreNotEqual(definition, former);
        var formerTable = Regex.Replace(former, """^\s*CREATE\s+TABLE\s+(?:"app_settings"|app_settings)""", "CREATE TABLE app_settings_v27");
        ExecuteSql($"""
            {formerTable};
            INSERT INTO app_settings_v27 SELECT * FROM app_settings;
            DROP TRIGGER prevent_app_settings_deletion;
            DROP TABLE app_settings;
            ALTER TABLE app_settings_v27 RENAME TO app_settings;
            CREATE TRIGGER prevent_app_settings_deletion
            BEFORE DELETE ON app_settings
            BEGIN
                SELECT RAISE(ABORT, 'app_settings is a required singleton row');
            END;
            PRAGMA user_version = 27;
            """);
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("UPDATE app_settings SET avatar_preset_id = 'preset-chameleon';"));

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();
        var store = new LocalStore(database);

        Assert.AreEqual(settings, store.GetSettings());
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
        var chameleon = settings with { AvatarPresetId = AvatarStoryboard.ChameleonPresetId };
        store.SaveSettings(chameleon);
        Assert.AreEqual(chameleon, store.GetSettings());
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("UPDATE app_settings SET avatar_preset_id = 'preset-unknown';"));
        Assert.ThrowsExactly<SqliteException>(() => ExecuteSql("DELETE FROM app_settings;"));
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
        using var firstConnection = Database.OpenConnection();
        using var secondConnection = Database.OpenConnection();

        Assert.AreEqual(1, ExecuteScalarInt32(firstConnection, "PRAGMA foreign_keys;"));
        Assert.AreEqual(1, ExecuteScalarInt32(secondConnection, "PRAGMA foreign_keys;"));
    }

    [TestMethod]
    public void Schema_EnforcesPackageCardTagReviewAndSingletonConstraints()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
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
        ExecuteSql("UPDATE card_review_state SET level = 6 WHERE card_id = $id;",
            ("$id", card.Id));
        Assert.AreEqual(6, Store.GetReviewState(card.Id)!.Level);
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
    public void MigrationFailure_RollsBackPartialSchemaAndPreservesExistingData()
    {
        var databasePath = Path.Combine(TestDirectory, "blocked-migration.db");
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
        var databasePath = Path.Combine(TestDirectory, "newer-schema.db");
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
        var blockerPath = Path.Combine(TestDirectory, "not-a-directory");
        File.WriteAllText(blockerPath, "occupied");
        var inaccessiblePath = Path.Combine(blockerPath, "database.db");

        var exception = Assert.ThrowsExactly<LocalStorageException>(
            () => new LocalDatabase(inaccessiblePath).Initialize());

        StringAssert.Contains(exception.Message, "base locale n’a pas pu être initialisée");
        Assert.IsNotNull(exception.InnerException);
        Assert.IsFalse(File.Exists(inaccessiblePath));
    }

    [TestMethod]
    public void Initialize_MigratesVersionNineteenWithOriginalDisplaySizesAndPreservesPreferences()
    {
        var settings = Store.GetSettings() with { UiLanguage = "en", IntervalSeconds = 1200 };
        Store.SaveSettings(settings);
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN avatar_size_percent;
            ALTER TABLE app_settings DROP COLUMN bubble_size_percent;
            PRAGMA user_version = 19;
            """);

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();

        Assert.AreEqual(settings, new LocalStore(database).GetSettings());
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("UPDATE app_settings SET avatar_size_percent = 49;"));
        Assert.ThrowsExactly<SqliteException>(() =>
            ExecuteSql("UPDATE app_settings SET bubble_size_percent = 201;"));
    }

    [TestMethod]
    public void Initialize_IsIdempotentAndKeepsExistingSettingsAndPackageData()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var settings = AppSettings.Default with
        {
            ActivePackageId = package.Id,
            IntervalSeconds = 1200,
            AssistantEnabled = true,
            UiLanguage = "en"
        };
        Store.SaveSettings(settings);

        var reopenedDatabase = new LocalDatabase(DatabaseFilePath);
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
        var corruptPath = Path.Combine(TestDirectory, "corrupt.db");
        var originalContent = System.Text.Encoding.UTF8.GetBytes("not a SQLite database");
        File.WriteAllBytes(corruptPath, originalContent);

        Assert.ThrowsExactly<LocalStorageException>(
            () => new LocalDatabase(corruptPath).Initialize());

        CollectionAssert.AreEqual(originalContent, File.ReadAllBytes(corruptPath));
    }
}
