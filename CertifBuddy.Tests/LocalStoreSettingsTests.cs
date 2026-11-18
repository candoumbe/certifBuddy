using CertifBuddy.Core;
using CertifBuddy.Infrastructure;
using Microsoft.Data.Sqlite;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class LocalStoreSettingsTests : LocalStoreTestBase
{
    [TestMethod]
    [DataRow(50, 200)]
    [DataRow(150, 80)]
    [DataRow(200, 50)]
    public void SaveSettings_PersistsIndependentAvatarAndBubbleSizesAcrossRestart(int avatarSize, int bubbleSize)
    {
        Assert.AreEqual(100, Store.GetSettings().AvatarSizePercent);
        Assert.AreEqual(100, Store.GetSettings().BubbleSizePercent);
        Store.SaveSettings(Store.GetSettings() with
        {
            AvatarSizePercent = avatarSize,
            BubbleSizePercent = bubbleSize
        });
        Store.SaveSettings(Store.GetSettings() with { UiLanguage = "en" });

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();
        var settings = new LocalStore(database).GetSettings();
        Assert.AreEqual(avatarSize, settings.AvatarSizePercent);
        Assert.AreEqual(bubbleSize, settings.BubbleSizePercent);
        Assert.AreEqual("en", settings.UiLanguage);
    }

    [TestMethod]
    [DataRow(49, 100)]
    [DataRow(201, 100)]
    [DataRow(100, 49)]
    [DataRow(100, 201)]
    public void SaveSettings_RejectsInvalidDisplaySizesWithoutChangingPreferences(int avatarSize, int bubbleSize)
    {
        var before = Store.GetSettings();
        Assert.ThrowsExactly<LocalStorageException>(() => Store.SaveSettings(before with
        {
            AvatarSizePercent = avatarSize,
            BubbleSizePercent = bubbleSize
        }));
        Assert.AreEqual(before, Store.GetSettings());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SaveSettings_PersistsTeamsPauseAcrossRestartAndOtherPreferenceChanges(bool enabled)
    {
        Assert.IsTrue(Store.GetSettings().PauseDuringTeamsMeetings);
        Store.SaveSettings(Store.GetSettings() with { PauseDuringTeamsMeetings = enabled });
        Store.SaveSettings(Store.GetSettings() with { UiLanguage = "en", IntervalSeconds = 1200 });

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();
        var settings = new LocalStore(database).GetSettings();
        Assert.AreEqual(enabled, settings.PauseDuringTeamsMeetings);
        Assert.AreEqual("en", settings.UiLanguage);
        Assert.AreEqual(1200, settings.IntervalSeconds);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SaveSettings_PersistsLaunchAtStartupAcrossRestart(bool enabled)
    {
        Assert.IsTrue(Store.GetSettings().LaunchAtStartup, "Launch at startup is enabled by default.");
        Store.SaveSettings(Store.GetSettings() with { LaunchAtStartup = enabled });
        Store.SaveSettings(Store.GetSettings() with { UiLanguage = "en" });

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();
        var settings = new LocalStore(database).GetSettings();
        Assert.AreEqual(enabled, settings.LaunchAtStartup);
        Assert.AreEqual("en", settings.UiLanguage);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SaveSettings_PersistsAutoHideCompanionAfterSeriesAcrossRestart(bool enabled)
    {
        Assert.IsFalse(Store.GetSettings().AutoHideCompanionAfterSeries);
        Store.SaveSettings(Store.GetSettings() with { AutoHideCompanionAfterSeries = enabled });
        Store.SaveSettings(Store.GetSettings() with { UiLanguage = "en" });

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();
        var settings = new LocalStore(database).GetSettings();
        Assert.AreEqual(enabled, settings.AutoHideCompanionAfterSeries);
        Assert.AreEqual("en", settings.UiLanguage);
    }

    [TestMethod]
    [DataRow(ManualReviewMode.OneQuestion)]
    [DataRow(ManualReviewMode.Series)]
    [DataRow(ManualReviewMode.Infinite)]
    public void SaveSettings_PersistsClickReviewModeAcrossRestart(ManualReviewMode mode)
    {
        Assert.AreEqual(ManualReviewMode.OneQuestion, Store.GetSettings().ClickReviewMode);
        Store.SaveSettings(Store.GetSettings() with { ClickReviewMode = mode });
        Store.SaveSettings(Store.GetSettings() with { UiLanguage = "en" });

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();
        var settings = new LocalStore(database).GetSettings();
        Assert.AreEqual(mode, settings.ClickReviewMode);
        Assert.AreEqual("en", settings.UiLanguage);
    }

    [TestMethod]
    [DataRow(ThemePreference.Light)]
    [DataRow(ThemePreference.Dark)]
    [DataRow(ThemePreference.System)]
    public void SaveSettings_PersistsUiThemeAcrossRestart(string theme)
    {
        Assert.AreEqual(ThemePreference.System, Store.GetSettings().UiTheme, "The theme follows Windows by default.");
        Store.SaveSettings(Store.GetSettings() with { UiTheme = theme });
        Store.SaveSettings(Store.GetSettings() with { UiLanguage = "en" });

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();
        var settings = new LocalStore(database).GetSettings();
        Assert.AreEqual(theme, settings.UiTheme);
        Assert.AreEqual("en", settings.UiLanguage);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("Dark")]
    [DataRow("high-contrast")]
    public void SaveSettings_RejectsUnknownUiThemeWithoutChangingSettings(string theme)
    {
        var before = Store.GetSettings();

        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.SaveSettings(before with { UiTheme = theme }));
        Assert.AreEqual(before, Store.GetSettings());
    }

    [TestMethod]
    public void SaveSettings_PersistsReviewSnoozeMinutesAcrossRestartAndOtherPreferenceChanges()
    {
        Assert.AreEqual(5, Store.GetSettings().ReviewSnoozeMinutes);
        Store.SaveSettings(Store.GetSettings() with { ReviewSnoozeMinutes = 20 });
        Store.SaveSettings(Store.GetSettings() with { UiLanguage = "en", IntervalSeconds = 1200 });

        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();
        var settings = new LocalStore(database).GetSettings();
        Assert.AreEqual(20, settings.ReviewSnoozeMinutes);
        Assert.AreEqual("en", settings.UiLanguage);
        Assert.AreEqual(1200, settings.IntervalSeconds);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(121)]
    public void SaveSettings_RejectsReviewSnoozeOutsideSupportedRange(int snoozeMinutes)
    {
        Assert.ThrowsExactly<LocalStorageException>(() => Store.SaveSettings(
            AppSettings.Default with { ReviewSnoozeMinutes = snoozeMinutes }));
        Assert.AreEqual(5, Store.GetSettings().ReviewSnoozeMinutes);
    }

    [TestMethod]
    public void SaveSettings_PersistsDailySlotsAndPreservesBothCadencesAcrossRestart()
    {
        DailyReviewSlot[] slots = [new(new TimeOnly(9, 0), 3), new(new TimeOnly(14, 30), long.MaxValue)];
        Store.SaveSettings(AppSettings.Default with
        {
            UseFixedSchedule = true,
            DailyReviewSlots = slots,
            IntervalSeconds = 1200,
            QuestionsPerSeries = 7
        });
        var database = new LocalDatabase(DatabaseFilePath);
        database.Initialize();
        var reopenedStore = new LocalStore(database);
        var settings = reopenedStore.GetSettings();
        Assert.IsTrue(settings.UseFixedSchedule);
        CollectionAssert.AreEqual(slots, settings.DailyReviewSlots!.ToArray());
        Assert.AreEqual(1200, settings.IntervalSeconds);
        Assert.AreEqual(7L, settings.QuestionsPerSeries);

        reopenedStore.SaveSettings(settings with { UseFixedSchedule = false });

        var intervalSettings = reopenedStore.GetSettings();
        Assert.IsFalse(intervalSettings.UseFixedSchedule);
        CollectionAssert.AreEqual(slots, intervalSettings.DailyReviewSlots!.ToArray());
        Assert.AreEqual(1200, intervalSettings.IntervalSeconds);
        Assert.AreEqual(7L, intervalSettings.QuestionsPerSeries);
    }

    [TestMethod]
    public void SaveSettings_RejectsInvalidDailySchedulesWithoutChangingPreferences()
    {
        DailyReviewSlot[][] invalidSchedules =
        [
            [],
            [new(new TimeOnly(9, 0), 0)],
            [new(new TimeOnly(9, 0), 1), new(new TimeOnly(9, 0), 5)],
            [new(new TimeOnly(9, 0, 1), 2)]
        ];
        foreach (var slots in invalidSchedules)
        {
            Assert.ThrowsExactly<LocalStorageException>(() => Store.SaveSettings(
                AppSettings.Default with { UseFixedSchedule = true, DailyReviewSlots = slots }));
            Assert.AreEqual(AppSettings.Default, Store.GetSettings());
        }
    }

    [TestMethod]
    [DataRow("not-json")]
    [DataRow("null")]
    [DataRow("[null]")]
    [DataRow("[]")]
    [DataRow("[{\"Time\":\"09:00:00\",\"Questions\":0}]")]
    public void GetSettings_ReportsCorruptedDailySchedule(string json)
    {
        using var connection = Database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE app_settings SET use_fixed_schedule = 1, daily_review_slots = $json;";
        command.Parameters.AddWithValue("$json", json);
        command.ExecuteNonQuery();

        var exception = Assert.ThrowsExactly<LocalStorageException>(() => Store.GetSettings());
        Assert.AreEqual(LocalStorageErrorKind.Corrupted, exception.Kind);
    }

    [TestMethod]
    [DataRow("not-json")]
    [DataRow("null")]
    [DataRow("[null]")]
    [DataRow("[\"\"]")]
    [DataRow("[\"same\",\"same\"]")]
    public void GetSettings_ReportsCorruptedReviewPackageSelection(string json)
    {
        using var connection = Database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE app_settings SET review_package_ids = $json;";
        command.Parameters.AddWithValue("$json", json);
        command.ExecuteNonQuery();

        var exception = Assert.ThrowsExactly<LocalStorageException>(() => Store.GetSettings());
        Assert.AreEqual(LocalStorageErrorKind.Corrupted, exception.Kind);
    }

    [TestMethod]
    public void SaveSettings_SelectsOnePackageAndPersistsSelectionWithoutChangingOthers()
    {
        var (selectedPackage, selectedCards) = CreatePackageData(cardCount: 1);
        var (otherPackage, otherCards) = CreatePackageData(cardCount: 2);
        Store.CreatePackage(selectedPackage, selectedCards, Utc(2026, 10, 19, 9));
        Store.CreatePackage(otherPackage, otherCards, Utc(2026, 10, 19, 9));

        Store.SaveSettings(AppSettings.Default with { ActivePackageId = selectedPackage.Id });

        var reopenedDatabase = new LocalDatabase(DatabaseFilePath);
        reopenedDatabase.Initialize();
        var reopenedStore = new LocalStore(reopenedDatabase);
        Assert.AreEqual(selectedPackage.Id, reopenedStore.GetSettings().ActivePackageId);
        Assert.AreEqual(selectedPackage, reopenedStore.GetPackage(selectedPackage.Id));
        Assert.AreEqual(otherPackage, reopenedStore.GetPackage(otherPackage.Id));
        Assert.HasCount(1, reopenedStore.GetCards(selectedPackage.Id));
        Assert.HasCount(2, reopenedStore.GetCards(otherPackage.Id));
    }

    [TestMethod]
    public void SaveSettings_PersistsMultipleReviewPackagesAcrossRestart()
    {
        var (firstPackage, firstCards) = CreatePackageData(cardCount: 1);
        var (secondPackage, secondCards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(firstPackage, firstCards, Utc(2026, 10, 19, 9));
        Store.CreatePackage(secondPackage, secondCards, Utc(2026, 10, 19, 9));
        var selectedPackageIds = new[] { firstPackage.Id, secondPackage.Id };

        Store.SaveSettings(AppSettings.Default with
        {
            ActivePackageId = firstPackage.Id,
            AssistantEnabled = true,
            ReviewPackageIds = selectedPackageIds
        });

        var reopenedDatabase = new LocalDatabase(DatabaseFilePath);
        reopenedDatabase.Initialize();
        var reopenedSettings = new LocalStore(reopenedDatabase).GetSettings();

        CollectionAssert.AreEqual(selectedPackageIds, reopenedSettings.ReviewPackageIds!.ToArray());
        Assert.IsTrue(reopenedSettings.AssistantEnabled);
    }

    [TestMethod]
    public void SaveSettings_RejectsDuplicateOrMissingReviewPackageIds()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));

        Assert.ThrowsExactly<LocalStorageException>(() => Store.SaveSettings(
            AppSettings.Default with
            {
                ReviewPackageIds = [package.Id, package.Id]
            }));
        Assert.ThrowsExactly<LocalStorageException>(() => Store.SaveSettings(
            AppSettings.Default with
            {
                ReviewPackageIds = [Guid.NewGuid().ToString("D")]
            }));
        Assert.AreEqual(AppSettings.Default, Store.GetSettings());
    }

    [TestMethod]
    public void SaveSettings_PersistsValidValuesAndRejectsConstraintViolations()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var settings = new AppSettings(
            package.Id,
            7200,
            true,
            "en",
            "monitor-1",
            0.0,
            1.0,
            3_000_000_000L);

        Store.SaveSettings(settings);

        Assert.AreEqual(settings, Store.GetSettings());
        Store.SaveSettings(settings with { IntervalSeconds = 60 });
        Assert.AreEqual(60, Store.GetSettings().IntervalSeconds);
        Store.SaveSettings(settings with { IntervalSeconds = 600 });
        Assert.AreEqual(600, Store.GetSettings().IntervalSeconds);
        Store.SaveSettings(settings with { IntervalSeconds = 7260 });
        Assert.AreEqual(7260, Store.GetSettings().IntervalSeconds);
        Store.SaveSettings(settings with { IntervalSeconds = 2_147_483_640 });
        Assert.AreEqual(2_147_483_640, Store.GetSettings().IntervalSeconds);
        Store.SaveSettings(settings);
        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.SaveSettings(settings with { IntervalSeconds = 59 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.SaveSettings(settings with { IntervalSeconds = 61 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.SaveSettings(settings with { IntervalSeconds = 7199 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.SaveSettings(settings with { IntervalSeconds = 7201 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.SaveSettings(settings with { IntervalSeconds = int.MaxValue }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.SaveSettings(settings with { QuestionsPerSeries = 0 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.SaveSettings(settings with { QuestionsPerSeries = -1 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.SaveSettings(settings with { UiLanguage = "fr-FR" }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.SaveSettings(settings with { PositionX = 1.01 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.SaveSettings(settings with { PositionY = -0.01 }));
        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.SaveSettings(settings with { AvatarPresetId = "preset-unapproved" }));
        Assert.AreEqual(settings, Store.GetSettings());
    }

    [TestMethod]
    public void SaveSettings_PersistsCompanionWanderingPreferenceAcrossRestart()
    {
        foreach (var enabled in new[] { false, true })
        {
            var settings = AppSettings.Default with { CompanionWanderingEnabled = enabled };
            Store.SaveSettings(settings);

            var reopenedDatabase = new LocalDatabase(DatabaseFilePath);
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
            Store.SaveSettings(settings);

            var reopenedDatabase = new LocalDatabase(DatabaseFilePath);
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
        Store.SaveSettings(settings);

        var reopenedDatabase = new LocalDatabase(DatabaseFilePath);
        reopenedDatabase.Initialize();

        Assert.AreEqual(
            long.MaxValue,
            new LocalStore(reopenedDatabase).GetSettings().QuestionsPerSeries);
    }

    [TestMethod]
    public void SaveSettings_StorageFailureReportsErrorAndKeepsPreviousSettings()
    {
        var previousSettings = AppSettings.Default with { QuestionsPerSeries = 12 };
        Store.SaveSettings(previousSettings);
        ExecuteSql("""
            CREATE TRIGGER reject_app_settings_update
            BEFORE UPDATE ON app_settings
            BEGIN
                SELECT RAISE(ABORT, 'settings write rejected');
            END;
            """);

        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.SaveSettings(previousSettings with
            {
                QuestionsPerSeries = 14,
                IntervalSeconds = 1200,
                AvatarPresetId = AvatarStoryboard.FoxPresetId
            }));

        Assert.AreEqual(previousSettings, Store.GetSettings());
    }

    [TestMethod]
    public void SaveCompanionPosition_PersistsMonitorAndPositionAcrossRestartWithoutChangingOtherSettings()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var settings = new AppSettings(package.Id, 1200, true, "en", null, null, null);
        Store.SaveSettings(settings);

        Store.SaveCompanionPosition(@"\\.\DISPLAY2", new NormalizedPosition(0.25, 1));

        var reopenedDatabase = new LocalDatabase(DatabaseFilePath);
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
        Store.SaveCompanionPosition("monitor-1", new NormalizedPosition(0.1, 0.2));

        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.SaveCompanionPosition(monitorDeviceId, new NormalizedPosition(x, y)));

        var settings = Store.GetSettings();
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
            () => Store.SaveSettings(AppSettings.Default with
            {
                ActivePackageId = Guid.NewGuid().ToString("D")
            }));

        Assert.AreEqual(AppSettings.Default, Store.GetSettings());
        Assert.IsNull(Store.GetPackage(package.Id));
    }

    [TestMethod]
    public void SaveSettings_RefusesToEnableAssistantWithoutActivePackage()
    {
        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.SaveSettings(AppSettings.Default with { AssistantEnabled = true }));

        Assert.AreEqual(AppSettings.Default, Store.GetSettings());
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
            () => Store.SaveSettings(AppSettings.Default with
            {
                ActivePackageId = package.Id,
                AssistantEnabled = true
            }));

        Assert.AreEqual(AppSettings.Default, Store.GetSettings());
        Assert.AreEqual(0, Store.GetPackageSummaries().Single().CardCount);
    }
}
