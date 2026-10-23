using CertifBuddy.Core;
using CertifBuddy.Infrastructure;
using Microsoft.Data.Sqlite;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class LocalStoreSettingsTests : LocalStoreTestBase
{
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
