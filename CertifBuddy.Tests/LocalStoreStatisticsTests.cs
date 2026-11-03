using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class LocalStoreStatisticsTests : LocalStoreTestBase
{
    [TestMethod]
    public void GetCardLevelTimeline_FiltersPackagesAndMatchesCurrentDistributionIncludingManualLevels()
    {
        var now = Utc(2026, 11, 3, 10);
        var first = CreatePackageData(2);
        var second = CreatePackageData(1);
        Store.CreatePackage(first.Package,
            first.Cards.Select(card => card with { CreatedAt = now.AddDays(-2) }).ToArray(), now.AddDays(-2));
        Store.CreatePackage(second.Package,
            second.Cards.Select(card => card with { CreatedAt = now.AddDays(-1) }).ToArray(), now.AddDays(-1));
        CompleteReviews(first.Cards[0].Id, now.AddDays(-1), "G");
        ExecuteSql("UPDATE card_review_state SET level = 5 WHERE card_id = $id;",
            ("$id", first.Cards[1].Id));
        var periods = Store.GetCardLevelTimeline(first.Package.Id, new(2026, 11, 1), new(2026, 11, 3),
            TimeZoneInfo.Utc, now);
        Assert.AreEqual(new PackageCardReviewDistribution(2, 0, 0, 0, 0, 0, 0), periods[0].Distribution);
        Assert.AreEqual(new PackageCardReviewDistribution(1, 0, 1, 0, 0, 0, 0), periods[1].Distribution);
        Assert.AreEqual(Store.GetPackageCardReviewDistribution(first.Package.Id, now), periods[^1].Distribution);
        var global = Store.GetCardLevelTimeline(null, new(2026, 11, 1), new(2026, 11, 3),
            TimeZoneInfo.Utc, now);
        Assert.AreEqual(3, global[^1].Distribution.Total);
        Assert.AreEqual(Store.GetPackageCardReviewDistribution(null, now), global[^1].Distribution);
        Assert.IsTrue(Store.DeletePackage(first.Package.Id));
        var afterDeletion = Store.GetCardLevelTimeline(null, new(2026, 11, 1), new(2026, 11, 3),
            TimeZoneInfo.Utc, now);
        Assert.AreEqual(0, afterDeletion[0].Distribution.Total);
        Assert.AreEqual(1, afterDeletion[^1].Distribution.Total);
    }

    [TestMethod]
    public void GetPackageCardReviewDistribution_GroupsAllLevelsAtFiveAndAbove()
    {
        var (package, cards) = CreatePackageData(2);
        Store.CreatePackage(package, cards, package.CreatedAt);
        ExecuteSql("UPDATE card_review_state SET level = 5 WHERE card_id = $id;", ("$id", cards[0].Id));
        ExecuteSql("UPDATE card_review_state SET level = 9 WHERE card_id = $id;", ("$id", cards[1].Id));

        var distribution = Store.GetPackageCardReviewDistribution(package.Id, package.CreatedAt);

        Assert.AreEqual(2, distribution.Level5OrAbove);
        Assert.AreEqual(2, distribution.Total);
    }

    [TestMethod]
    public void GetReviewTimelineStatistics_FiltersByPackageOrGlobalScopeAndLocalDateRange()
    {
        var firstDay = new DateOnly(2026, 10, 5);
        var (firstPackage, firstCards) = CreatePackageData(cardCount: 2);
        var (secondPackage, secondCards) = CreatePackageData(cardCount: 1);
        var createdAt = Utc(2026, 10, 4, 9);
        Store.CreatePackage(firstPackage, firstCards, createdAt);
        Store.CreatePackage(secondPackage, secondCards, createdAt);

        var firstPackageReview = Store.StartReview(firstCards[0].Id, Utc(2026, 10, 5, 4));
        Store.CompleteReview(
            firstPackageReview.Id,
            Utc(2026, 10, 5, 4, 1),
            ReviewOutcome.Good);
        var outsideRangeReview = Store.StartReview(firstCards[1].Id, Utc(2026, 10, 6, 4));
        Store.CompleteReview(
            outsideRangeReview.Id,
            Utc(2026, 10, 6, 4, 1),
            ReviewOutcome.Passed);
        var secondPackageReview = Store.StartReview(secondCards[0].Id, Utc(2026, 10, 5, 5));
        Store.CompleteReview(
            secondPackageReview.Id,
            Utc(2026, 10, 5, 5, 1),
            ReviewOutcome.Easy);

        var packageTimeline = Store.GetReviewTimelineStatistics(
            firstPackage.Id,
            firstDay,
            firstDay,
            TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"));
        var globalTimeline = Store.GetReviewTimelineStatistics(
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
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var filter = new ReviewTimelineFilter(
            package.Id,
            new DateOnly(2026, 10, 19),
            new DateOnly(2026, 10, 19));

        Assert.IsTrue(Store.DeletePackage(package.Id));

        var result = Store.GetReviewTimelineStatistics(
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
        Store.CreatePackage(activePackage, activeCards, shownAt);
        Store.CreatePackage(filteredPackage, filteredCards, shownAt);
        Store.SaveSettings(AppSettings.Default with { ActivePackageId = activePackage.Id });

        var review = Store.StartReview(filteredCards[0].Id, shownAt);
        Store.CompleteReview(review.Id, shownAt.AddMinutes(1), ReviewOutcome.Good);
        var filter = new ReviewTimelineFilter(
            filteredPackage.Id,
            new DateOnly(2026, 10, 19),
            new DateOnly(2026, 10, 19));

        var result = Store.GetReviewTimelineStatistics(
            filter.PackageId,
            filter.StartDate,
            filter.EndDate,
            TimeZoneInfo.Utc);

        Assert.AreEqual(1, Assert.ContainsSingle(result.Periods).Good);
        Assert.AreEqual(activePackage.Id, Store.GetSettings().ActivePackageId);
    }

    [TestMethod]
    public void GetReviewStatistics_ReturnsExactPackageEventCountsAndReviewStates()
    {
        var now = Utc(2026, 10, 19, 10);
        var (package, cards) = CreatePackageData(cardCount: 7);
        Store.CreatePackage(package, cards, now.AddDays(-1));

        var again = Store.StartReview(cards[0].Id, now.AddMinutes(-10));
        Store.CompleteReview(again.Id, now.AddMinutes(-2), ReviewOutcome.Again);
        var hard = Store.StartReview(cards[1].Id, now.AddMinutes(-9));
        Store.CompleteReview(hard.Id, now.AddMinutes(-1), ReviewOutcome.Hard);
        var good = Store.StartReview(cards[2].Id, now.AddMinutes(-8));
        Store.CompleteReview(good.Id, now, ReviewOutcome.Good);
        var easy = Store.StartReview(cards[3].Id, now.AddMinutes(-7));
        Store.CompleteReview(easy.Id, now, ReviewOutcome.Easy);
        var passed = Store.StartReview(cards[4].Id, now.AddMinutes(-6));
        Store.CompleteReview(passed.Id, now, ReviewOutcome.Passed);
        var noResult = Store.StartReview(cards[5].Id, now.AddMinutes(-5));
        Store.CompleteReview(noResult.Id, now, ReviewOutcome.NoResult);
        ExecuteSql("""
            UPDATE card_review_state
            SET due_at = $due_at
            WHERE card_id = $card_id;
            """,
            ("$due_at", SqlDate(now.AddDays(1))),
            ("$card_id", cards[6].Id));

        var statistics = Store.GetReviewStatistics(package.Id, now);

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
        Store.CreatePackage(firstPackage, firstCards, now.AddDays(-1));
        Store.CreatePackage(secondPackage, secondCards, now.AddDays(-2));

        var good = Store.StartReview(firstCards[0].Id, now.AddMinutes(-10));
        Store.CompleteReview(good.Id, now, ReviewOutcome.Good);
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

        var globalStatistics = Store.GetReviewStatistics(null, now);
        var secondPackageStatistics = Store.GetReviewStatistics(secondPackage.Id, now);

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
        var statistics = Store.GetReviewStatistics(null, Utc(2026, 10, 19, 10));

        Assert.AreEqual(
            new ReviewStatistics(0, 0, 0, 0, 0, 0, 0, 0, null, null),
            statistics);
    }

    [TestMethod]
    public void GetReviewStatistics_PersistsOnceAcrossReopenAndRepeatedCompletion()
    {
        var now = Utc(2026, 10, 19, 10);
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, now.AddDays(-1));
        var review = Store.StartReview(cards[0].Id, now.AddMinutes(-1));

        Assert.AreEqual(
            new ReviewStatistics(1, 0, 0, 0, 0, 0, 0, 1, null, 0m),
            Store.GetReviewStatistics(package.Id, now));

        Store.CompleteReview(review.Id, now, ReviewOutcome.Good);
        var reopenedDatabase = new LocalDatabase(DatabaseFilePath);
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
        Store.CreatePackage(package, cards, now.AddDays(-1));
        var review = Store.StartReview(cards[0].Id, now.AddMinutes(-1));
        Store.CompleteReview(review.Id, now, ReviewOutcome.Easy);

        Assert.IsTrue(Store.DeletePackage(package.Id));

        Assert.AreEqual(
            new ReviewStatistics(0, 0, 0, 0, 0, 0, 0, 0, null, null),
            Store.GetReviewStatistics(null, now));
        Assert.AreEqual(
            new ReviewStatistics(0, 0, 0, 0, 0, 0, 0, 0, null, null),
            Store.GetReviewStatistics(package.Id, now));
    }

    [TestMethod]
    public void GetReviewStatistics_ReflectsCardDeletionAndCascadedHistory()
    {
        var now = Utc(2026, 10, 19, 10);
        var (package, cards) = CreatePackageData(cardCount: 2);
        Store.CreatePackage(package, cards, now.AddDays(-1));
        var review = Store.StartReview(cards[0].Id, now.AddMinutes(-1));
        Store.CompleteReview(review.Id, now, ReviewOutcome.Good);

        Assert.AreEqual(
            new ReviewStatistics(1, 0, 0, 1, 0, 0, 0, 1, now.AddHours(1), 0.5m),
            Store.GetReviewStatistics(package.Id, now));

        ExecuteSql(
            "DELETE FROM cards WHERE id = $card_id;",
            ("$card_id", cards[0].Id));

        Assert.AreEqual(
            new ReviewStatistics(0, 0, 0, 0, 0, 0, 0, 1, null, 0m),
            Store.GetReviewStatistics(package.Id, now));
    }

    [TestMethod]
    public void GetReviewStatistics_RejectsBlankPackageId()
    {
        Assert.ThrowsExactly<ArgumentException>(
            () => Store.GetReviewStatistics("", Utc(2026, 10, 19, 10)));
        Assert.ThrowsExactly<ArgumentException>(
            () => Store.GetReviewStatistics("  ", Utc(2026, 10, 19, 10)));
    }

    [TestMethod]
    public void GetPackageCardReviewDistribution_ClassifiesCardsAndHonorsPackageScope()
    {
        var now = Utc(2026, 10, 19, 10);
        var (firstPackage, firstCards) = CreatePackageData(cardCount: 4);
        var (secondPackage, secondCards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(firstPackage, firstCards, now.AddDays(-2));
        Store.CreatePackage(secondPackage, secondCards, now.AddDays(-2));
        ExecuteSql(
            """
            UPDATE card_review_state
            SET last_reviewed_at = $reviewed_at, due_at = $due_at
            WHERE card_id = $card_id;
            """,
            ("$reviewed_at", SqlDate(now.AddDays(-1))),
            ("$due_at", SqlDate(now)),
            ("$card_id", firstCards[1].Id));
        CompleteReviews(firstCards[2].Id, now.AddDays(-1), "GGGG");
        ExecuteSql(
            """
            UPDATE card_review_state
            SET last_reviewed_at = $reviewed_at, due_at = $due_at
            WHERE card_id = $card_id;
            """,
            ("$reviewed_at", SqlDate(now.AddDays(-1))),
            ("$due_at", SqlDate(now.AddHours(-1))),
            ("$card_id", secondCards[0].Id));

        var packageDistribution = Store.GetPackageCardReviewDistribution(firstPackage.Id, now);
        var globalDistribution = Store.GetPackageCardReviewDistribution(null, now);

        Assert.AreEqual(new PackageCardReviewDistribution(2, 1, 0, 0, 0, 1, 0), packageDistribution);
        Assert.AreEqual(new PackageCardReviewDistribution(2, 2, 0, 0, 0, 1, 0), globalDistribution);
        Assert.AreEqual(4, packageDistribution.Total);
    }

    [TestMethod]
    public void GetPackageCardReviewDistribution_CountsEachCardOnceAcrossAllLevelsAndDeletion()
    {
        var now = Utc(2026, 11, 3, 9);
        var (package, cards) = CreatePackageData(8);
        Store.CreatePackage(package, cards, now);
        Store.StartReview(cards[1].Id, now);
        CompleteReviews(cards[1].Id, now, "PN");
        for (var level = 1; level <= 5; level++)
        {
            ExecuteSql("UPDATE card_review_state SET level = $level WHERE card_id = $id;",
                ("$level", level), ("$id", cards[level + 1].Id));
        }

        CompleteReviews(cards[7].Id, now, "GGGA");
        var distribution = Store.GetPackageCardReviewDistribution(package.Id, now);

        Assert.AreEqual(new PackageCardReviewDistribution(1, 2, 1, 1, 1, 1, 1), distribution);
        Assert.AreEqual(8, distribution.Total, "Multiple presentations must not count the same card twice.");
        Assert.IsTrue(Store.DeleteCard(package.Id, cards[1].Id));
        Assert.AreEqual(new PackageCardReviewDistribution(1, 1, 1, 1, 1, 1, 1),
            Store.GetPackageCardReviewDistribution(package.Id, now));
        Assert.IsTrue(Store.DeletePackage(package.Id));
        Assert.AreEqual(new PackageCardReviewDistribution(0, 0, 0, 0, 0, 0, 0),
            Store.GetPackageCardReviewDistribution(null, now));
    }

    [TestMethod]
    [DataRow("", -1)]
    [DataRow("G", 1)]
    [DataRow("GG", 2)]
    [DataRow("GGG", 3)]
    [DataRow("GGGG", 4)]
    [DataRow("GGGGG", 5)]
    [DataRow("E", 2)]
    [DataRow("GE", 3)]
    [DataRow("EE", 4)]
    [DataRow("EEE", 5)]
    [DataRow("EEEE", 5)]
    [DataRow("H", 0)]
    [DataRow("A", 0)]
    [DataRow("P", 0)]
    [DataRow("N", 0)]
    [DataRow("GHHH", 1)]
    [DataRow("GGGHPN", 3)]
    [DataRow("GHGPGNG", 4)]
    [DataRow("GGGAG", 1)]
    [DataRow("GGGAGGGG", 4)]
    [DataRow("GGGGAG", 1)]
    [DataRow("GGGGAGGGG", 4)]
    public void GetPackageCardReviewDistribution_UsesExactCurrentLevelRegardlessOfDeadline(
        string outcomes,
        int expectedLevel)
    {
        var now = Utc(2026, 10, 19, 10);
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, now.AddDays(-1));
        CompleteReviews(cards[0].Id, now, outcomes);
        var expected = DistributionForLevel(expectedLevel);

        Assert.AreEqual(expected, Store.GetPackageCardReviewDistribution(package.Id, now.AddHours(1)));
        Assert.AreEqual(expected, Store.GetPackageCardReviewDistribution(package.Id, now.AddYears(1)),
            "The level distribution must not depend on the next review deadline.");

        var reopenedDatabase = new LocalDatabase(DatabaseFilePath);
        reopenedDatabase.Initialize();
        var reopenedStore = new LocalStore(reopenedDatabase);
        Assert.AreEqual(expected, reopenedStore.GetPackageCardReviewDistribution(package.Id, now.AddYears(1)));
    }

    [TestMethod]
    public void GetPackageCardReviewDistribution_IgnoresUnansweredReviews()
    {
        var now = Utc(2026, 10, 19, 10);
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, now);
        Store.StartReview(cards[0].Id, now);
        Assert.AreEqual(new PackageCardReviewDistribution(0, 1, 0, 0, 0, 0, 0),
            Store.GetPackageCardReviewDistribution(package.Id, now),
            "A displayed card is seen, but an unanswered review is not a validation.");
        CompleteReviews(cards[0].Id, now, "GGG");
        Store.StartReview(cards[0].Id, now.AddHours(1));

        Assert.AreEqual(new PackageCardReviewDistribution(0, 0, 0, 0, 1, 0, 0),
            Store.GetPackageCardReviewDistribution(package.Id, now.AddHours(2)),
            "An unanswered review must preserve level three.");
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    public void GetPackageCardReviewDistribution_ManualLevelChangeUsesCurrentLevel(
        int level)
    {
        var now = Utc(2026, 10, 19, 10);
        var (package, cards) = CreatePackageData(1);
        Store.CreatePackage(package, cards, now);
        var content = new CardContent("Question", "Answer", null, null, []);
        Assert.IsTrue(Store.UpdateCard(cards[0].Id, content, 5));
        Assert.AreEqual(new PackageCardReviewDistribution(0, 0, 0, 0, 0, 0, 1),
            Store.GetPackageCardReviewDistribution(package.Id, now));

        Assert.IsTrue(Store.UpdateCard(cards[0].Id, content, level));

        var expected = DistributionForLevel(level == 0 ? -1 : level);
        Assert.AreEqual(expected, Store.GetPackageCardReviewDistribution(package.Id, now));
        Assert.AreEqual(expected, Store.GetPackageCardReviewDistribution(null, now.AddYears(1)));
        Assert.IsEmpty(Store.GetReviewEvents(package.Id),
            "Manual levels do not create review history.");
    }

    private static PackageCardReviewDistribution DistributionForLevel(int level) => new(
        level == -1 ? 1 : 0,
        level == 0 ? 1 : 0,
        level == 1 ? 1 : 0,
        level == 2 ? 1 : 0,
        level == 3 ? 1 : 0,
        level == 4 ? 1 : 0,
        level == 5 ? 1 : 0);

    private void CompleteReviews(string cardId, DateTimeOffset start, string outcomes)
    {
        for (var index = 0; index < outcomes.Length; index++)
        {
            var outcome = outcomes[index] switch
            {
                'G' => ReviewOutcome.Good,
                'E' => ReviewOutcome.Easy,
                'H' => ReviewOutcome.Hard,
                'A' => ReviewOutcome.Again,
                'P' => ReviewOutcome.Passed,
                'N' => ReviewOutcome.NoResult,
                _ => throw new ArgumentOutOfRangeException(nameof(outcomes))
            };
            var shownAt = start.AddMinutes(index * 2);
            var review = Store.StartReview(cardId, shownAt);
            Store.CompleteReview(review.Id, shownAt.AddMinutes(1), outcome);
        }
    }

    [TestMethod]
    public void GetPackageCardReviewDistribution_EmptyStoreReturnsZeroCounts()
    {
        var distribution = Store.GetPackageCardReviewDistribution(
            null,
            Utc(2026, 10, 19, 10));

        Assert.AreEqual(new PackageCardReviewDistribution(0, 0, 0, 0, 0, 0, 0), distribution);
        Assert.AreEqual(0, distribution.Total);
    }
}
