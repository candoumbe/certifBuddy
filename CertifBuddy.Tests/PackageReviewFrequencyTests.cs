using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class PackageReviewFrequencyTests : LocalStoreTestBase
{
    [TestMethod]
    [DataRow(0, 100)]
    [DataRow(-1, 101)]
    [DataRow(101, -1)]
    [DataRow(70, 29)]
    [DataRow(70, 31)]
    public void Validate_RejectsInvalidPercentages(int first, int second)
    {
        Assert.ThrowsExactly<ArgumentException>(() => PackageReviewFrequency.Validate(
            ["a", "b"], new Dictionary<string, int> { ["a"] = first, ["b"] = second }));
    }

    [TestMethod]
    public void Validate_RequiresExactlyTheSelectedPackages()
    {
        Assert.ThrowsExactly<ArgumentException>(() => PackageReviewFrequency.Validate(
            ["a", "b"], new Dictionary<string, int> { ["a"] = 100 }));
        Assert.ThrowsExactly<ArgumentException>(() => PackageReviewFrequency.Validate(
            ["a", "b"], new Dictionary<string, int> { ["a"] = 50, ["other"] = 50 }));
        Assert.ThrowsExactly<ArgumentException>(() => PackageReviewFrequency.Validate(
            ["a", "a"], new Dictionary<string, int> { ["a"] = 50, ["b"] = 50 }));
        PackageReviewFrequency.Validate(["a", "b"], null);
        PackageReviewFrequency.Validate(["a", "b"],
            new Dictionary<string, int> { ["a"] = 1, ["b"] = 99 });
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(3)]
    [DataRow(100)]
    public void CreateEqual_PreservesMinimumAndExactTotal(int count)
    {
        var ids = Enumerable.Range(0, count).Select(index => $"package-{index}").ToArray();
        var percentages = PackageReviewFrequency.CreateEqual(ids);
        Assert.AreEqual(100, percentages.Values.Sum());
        Assert.HasCount(count, percentages);
        Assert.IsTrue(percentages.Values.All(value => value >= 1));
        if (count == 3)
        {
            CollectionAssert.AreEqual(new[] { 34, 33, 33 }, ids.Select(id => percentages[id]).ToArray());
        }
    }

    [TestMethod]
    public void CreateEqual_RejectsImpossibleDistributions()
    {
        Assert.ThrowsExactly<ArgumentException>(() => PackageReviewFrequency.CreateEqual([]));
        Assert.ThrowsExactly<ArgumentException>(() => PackageReviewFrequency.CreateEqual(["a", "a"]));
        Assert.ThrowsExactly<ArgumentException>(() => PackageReviewFrequency.CreateEqual(
            Enumerable.Range(0, 101).Select(index => index.ToString()).ToArray()));
    }

    [TestMethod]
    [DataRow(70)]
    [DataRow(1)]
    [DataRow(99)]
    public void SelectNextCardByPackageFrequency_UsesExactProportionsBeforeLevels(int firstPercent)
    {
        var now = Utc(2026, 11, 3, 10);
        var states = new[]
        {
            new CardReviewState("a-high", 5, now, now),
            new CardReviewState("a-low", 3, now.AddDays(10), now),
            new CardReviewState("b-low", 0, now, null)
        };
        var packages = new Dictionary<string, string>
        {
            ["a-high"] = "a", ["a-low"] = "a", ["b-low"] = "b"
        };
        var percentages = new Dictionary<string, int> { ["a"] = firstPercent, ["b"] = 100 - firstPercent };
        var selected = Enumerable.Range(0, 100).Select(index =>
            ReviewScheduler.SelectNextCardByPackageFrequency(states, now, packages, percentages,
                (index + 0.5) / 100)!.CardId).ToArray();

        Assert.AreEqual(firstPercent, selected.Count(id => id == "a-low"));
        Assert.AreEqual(100 - firstPercent, selected.Count(id => id == "b-low"));
        Assert.DoesNotContain("a-high", selected);
        Assert.AreEqual("b-low", ReviewScheduler.SelectNextCardByPackageFrequency(
            states, now, packages, percentages, firstPercent / 100.0)!.CardId);
    }

    [TestMethod]
    public void SelectNextCardByPackageFrequency_SkipsExhaustedPackagesAndAvoidsRepetition()
    {
        var now = Utc(2026, 11, 3, 10);
        var states = new[]
        {
            new CardReviewState("a-1", 0, now, null),
            new CardReviewState("b-1", 2, now, now),
            new CardReviewState("b-2", 2, now.AddDays(1), now)
        };
        var packages = new Dictionary<string, string>
        {
            ["a-1"] = "a", ["b-1"] = "b", ["b-2"] = "b"
        };
        var percentages = new Dictionary<string, int> { ["a"] = 99, ["b"] = 1 };
        Assert.AreEqual("b-2", ReviewScheduler.SelectNextCardByPackageFrequency(
            states, now, packages, percentages, 0, "b-1", new HashSet<string> { "a-1" })!.CardId);
        Assert.IsNull(ReviewScheduler.SelectNextCardByPackageFrequency(
            states, now, packages, percentages, 0, excludedCardIds: states.Select(s => s.CardId).ToHashSet()));
    }

    [TestMethod]
    [DataRow(-0.1)]
    [DataRow(1.0)]
    [DataRow(double.NaN)]
    public void SelectNextCardByPackageFrequency_RejectsInvalidSample(double sample)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            ReviewScheduler.SelectNextCardByPackageFrequency([], Utc(2026, 11, 3, 10),
                new Dictionary<string, string>(), new Dictionary<string, int> { ["a"] = 100 }, sample));
    }

    [TestMethod]
    public void SaveSettings_PersistsFrequenciesAndAppliesThemToAvailableCards()
    {
        var first = CreatePackageData(2);
        var second = CreatePackageData(1);
        Store.CreatePackage(first.Package, first.Cards, first.Package.CreatedAt);
        Store.CreatePackage(second.Package, second.Cards, second.Package.CreatedAt);
        var percentages = new Dictionary<string, int>
        {
            [first.Package.Id] = 70, [second.Package.Id] = 30
        };
        Store.SaveSettings(Store.GetSettings() with
        {
            ActivePackageId = first.Package.Id,
            ReviewPackageIds = [first.Package.Id, second.Package.Id],
            ReviewPackagePercentages = percentages
        });

        var reopenedDatabase = new LocalDatabase(DatabaseFilePath);
        reopenedDatabase.Initialize();
        var reopened = new LocalStore(reopenedDatabase);
        var restored = reopened.GetSettings().ReviewPackagePercentages!;
        Assert.AreEqual(70, restored[first.Package.Id]);
        Assert.AreEqual(30, restored[second.Package.Id]);
        Assert.AreEqual(second.Cards[0].Id, reopened.GetNextReviewCardId(
            new[] { first.Package.Id, second.Package.Id }, Utc(2026, 11, 3, 10),
            excludedCardIds: first.Cards.Select(card => card.Id).ToHashSet()));
        reopened.SaveSettings(reopened.GetSettings() with { UiLanguage = "en" });
        Assert.AreEqual(70, reopened.GetSettings().ReviewPackagePercentages![first.Package.Id]);
        Assert.IsTrue(reopened.RenamePackage(first.Package.Id, "Renamed package"));
        Assert.AreEqual(70, reopened.GetSettings().ReviewPackagePercentages![first.Package.Id]);

        var invalid = reopened.GetSettings() with
        {
            ReviewPackagePercentages = new Dictionary<string, int>
            {
                [first.Package.Id] = 0, [second.Package.Id] = 100
            }
        };
        Assert.ThrowsExactly<LocalStorageException>(() => reopened.SaveSettings(invalid));
        Assert.AreEqual(70, reopened.GetSettings().ReviewPackagePercentages![first.Package.Id]);
    }

    [TestMethod]
    [DataRow("not-json")]
    [DataRow("null")]
    [DataRow("{}")]
    [DataRow("{\"unknown\":100}")]
    public void GetSettings_ReportsCorruptedFrequencies(string json)
    {
        ExecuteSql("UPDATE app_settings SET review_package_percentages = $json;", ("$json", json));
        var exception = Assert.ThrowsExactly<LocalStorageException>(() => Store.GetSettings());
        Assert.AreEqual(LocalStorageErrorKind.Corrupted, exception.Kind);
    }

    [TestMethod]
    public void DeletePackage_RebalancesOnlyWhenASelectedPackageIsDeleted()
    {
        var first = CreatePackageData(1);
        var second = CreatePackageData(1);
        var unrelated = CreatePackageData(1);
        foreach (var data in new[] { first, second, unrelated })
        {
            Store.CreatePackage(data.Package, data.Cards, data.Package.CreatedAt);
        }

        Store.SaveSettings(Store.GetSettings() with
        {
            ActivePackageId = first.Package.Id,
            ReviewPackageIds = [first.Package.Id, second.Package.Id],
            ReviewPackagePercentages = new Dictionary<string, int>
            {
                [first.Package.Id] = 1, [second.Package.Id] = 99
            }
        });
        Assert.IsTrue(Store.DeletePackage(unrelated.Package.Id));
        Assert.AreEqual(1, Store.GetSettings().ReviewPackagePercentages![first.Package.Id]);
        Assert.IsTrue(Store.DeletePackage(first.Package.Id));
        var remaining = Store.GetSettings().ReviewPackagePercentages!;
        Assert.HasCount(1, remaining);
        Assert.AreEqual(100, remaining[second.Package.Id]);
        Assert.IsTrue(Store.DeletePackage(second.Package.Id));
        Assert.IsNull(Store.GetSettings().ReviewPackagePercentages);
    }

    [TestMethod]
    public void Initialize_MigratesVersionSeventeenWithoutChangingPreferences()
    {
        var settings = Store.GetSettings() with { UiLanguage = "en", IntervalSeconds = 1200 };
        Store.SaveSettings(settings);
        ExecuteSql("""
            ALTER TABLE app_settings DROP COLUMN review_package_percentages;
            ALTER TABLE app_settings DROP COLUMN avatar_size_percent;
            ALTER TABLE app_settings DROP COLUMN bubble_size_percent;
            PRAGMA user_version = 17;
            """);
        var migrated = new LocalDatabase(DatabaseFilePath);
        migrated.Initialize();
        Assert.AreEqual(settings, new LocalStore(migrated).GetSettings());
        Assert.AreEqual(LocalDatabase.CurrentSchemaVersion, QueryInt32("PRAGMA user_version;"));
    }
}
