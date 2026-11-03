using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class LocalStoreReviewTests : LocalStoreTestBase
{
    [TestMethod]
    public void StartReview_CreatesOpenEventWithTheCurrentReviewStateSnapshot()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var shownAt = Utc(2026, 10, 19, 10);

        var review = Store.StartReview(cards[0].Id, shownAt);

        Assert.AreEqual(cards[0].Id, review.CardId);
        Assert.AreEqual(shownAt, review.ShownAt);
        Assert.IsNull(review.AnsweredAt);
        Assert.IsNull(review.Outcome);
        Assert.AreEqual(0, review.LevelBefore);
        Assert.IsNull(review.LevelAfter);
        Assert.AreEqual(Utc(2026, 10, 19, 9), review.DueAtBefore);
        Assert.IsNull(review.DueAtAfter);
        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.StartReview(Guid.NewGuid().ToString("D"), shownAt));
    }

    [TestMethod]
    public void GetReviewEvents_ReturnsEventsInShownTimeOrder()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var later = Store.StartReview(cards[0].Id, Utc(2026, 10, 19, 11));
        var earlier = Store.StartReview(cards[1].Id, Utc(2026, 10, 19, 10));

        CollectionAssert.AreEqual(
            new[] { earlier.Id, later.Id },
            Store.GetReviewEvents(package.Id).Select(item => item.Id).ToArray());
    }

    [TestMethod]
    public void GetNextReviewCardId_UsesPackageEligibilityAndSkipsLastCardWhenPossible()
    {
        var (package, cards) = CreatePackageData(cardCount: 3);
        var (otherPackage, otherCards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        Store.CreatePackage(otherPackage, otherCards, Utc(2026, 10, 19, 9));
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

        Assert.AreEqual(expectedFirst.Id, Store.GetNextReviewCardId(package.Id, now));
        Assert.AreEqual(
            expectedSecond.Id,
            Store.GetNextReviewCardId(package.Id, now, expectedFirst.Id));
    }

    [TestMethod]
    public void GetNextReviewCardId_SelectsEligibleCardsFromAllSelectedPackagesOnly()
    {
        var (firstPackage, firstCards) = CreatePackageData(cardCount: 1);
        var (secondPackage, secondCards) = CreatePackageData(cardCount: 1);
        var (unselectedPackage, unselectedCards) = CreatePackageData(cardCount: 1);
        var now = Utc(2026, 10, 19, 10);
        Store.CreatePackage(firstPackage, firstCards, now);
        Store.CreatePackage(secondPackage, secondCards, now);
        Store.CreatePackage(unselectedPackage, unselectedCards, now);
        var selectedPackageIds = new[] { firstPackage.Id, secondPackage.Id };

        var first = Store.GetNextReviewCardId(selectedPackageIds, now);
        Assert.IsNotNull(first);
        CollectionAssert.Contains(
            firstCards.Concat(secondCards).Select(card => card.Id).ToArray(),
            first);

        var second = Store.GetNextReviewCardId(
            selectedPackageIds,
            now,
            excludedCardIds: new HashSet<string>([first], StringComparer.Ordinal));
        Assert.IsNotNull(second);
        CollectionAssert.Contains(
            firstCards.Concat(secondCards).Select(card => card.Id).ToArray(),
            second);
        Assert.AreNotEqual(first, second);
        Assert.IsFalse(unselectedCards.Any(card => card.Id == first || card.Id == second));
        Assert.IsNull(Store.GetNextReviewCardId(
            selectedPackageIds,
            now,
            excludedCardIds: new HashSet<string>([first, second], StringComparer.Ordinal)));
        Assert.IsNull(Store.GetNextReviewCardId(Array.Empty<string>(), now));
    }

    [TestMethod]
    public void GetNextReviewCardId_RotatesSelectedPackagesByLevelIgnoringFutureDeadlines()
    {
        var first = CreatePackageData(cardCount: 2);
        var second = CreatePackageData(cardCount: 2);
        var now = Utc(2026, 10, 19, 10);
        Store.CreatePackage(first.Package, first.Cards, now);
        Store.CreatePackage(second.Package, second.Cards, now);
        foreach (var card in first.Cards.Concat(second.Cards))
        {
            ExecuteSql("""
                UPDATE card_review_state
                SET level = $level, due_at = $due_at, last_reviewed_at = $last_reviewed_at
                WHERE card_id = $card_id;
                """,
                ("$level", card == first.Cards[1] || card == second.Cards[1] ? 1 : 0),
                ("$due_at", SqlDate(now.AddDays(7))),
                ("$last_reviewed_at", SqlDate(now)),
                ("$card_id", card.Id));
        }

        var ids = new[] { first.Package.Id, second.Package.Id };
        var packages = new[] { first, second }
            .OrderBy(data => data.Package.Id, StringComparer.Ordinal).ToArray();
        var excluded = new HashSet<string>(StringComparer.Ordinal);
        string? last = null;
        foreach (var expected in new[]
                 {
                     packages[0].Cards[0], packages[1].Cards[0],
                     packages[0].Cards[1], packages[1].Cards[1]
                 })
        {
            var actual = Store.GetNextReviewCardId(ids, now, last, excluded);
            Assert.AreEqual(expected.Id, actual);
            excluded.Add(expected.Id);
            last = expected.Id;
        }

        Assert.IsNull(Store.GetNextReviewCardId(ids, now, last, excluded));
    }

    [TestMethod]
    public void GetNextReviewCardId_ExcludesPresentedCardsAndRechecksEligibility()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);
        var now = Utc(2026, 10, 19, 9);
        Store.CreatePackage(package, cards, now);
        var excluded = new HashSet<string>(StringComparer.Ordinal);

        var first = Store.GetNextReviewCardId(package.Id, now);
        Assert.IsNotNull(first);
        excluded.Add(first);
        var second = Store.GetNextReviewCardId(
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

        Assert.IsNull(Store.GetNextReviewCardId(
            package.Id,
            now,
            excludedCardIds: excluded));
    }

    [TestMethod]
    public void GetNextReviewCardId_RejectsBlankPackageId()
    {
        Assert.ThrowsExactly<ArgumentException>(
            () => Store.GetNextReviewCardId("", Utc(2026, 10, 19, 10)));
        Assert.ThrowsExactly<ArgumentException>(
            () => Store.GetNextReviewCardId("   ", Utc(2026, 10, 19, 10)));
    }

    [TestMethod]
    public void CompleteReview_AtomicallyPersistsResultAndReviewStateAcrossDatabaseReopen()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = Store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        var answeredAt = Utc(2026, 10, 19, 10, 1);
        var dueAt = answeredAt.AddHours(1);

        var completed = Store.CompleteReview(
            review.Id,
            answeredAt,
            ReviewOutcome.Good);

        Assert.AreEqual(ReviewOutcome.Good, completed.Outcome);
        Assert.AreEqual(answeredAt, completed.AnsweredAt);
        Assert.AreEqual(1, completed.LevelAfter);
        Assert.AreEqual(dueAt, completed.DueAtAfter);

        var reopenedDatabase = new LocalDatabase(DatabaseFilePath);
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
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = Store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        ExecuteSql("""
            CREATE TRIGGER reject_review_state_update
            BEFORE UPDATE ON card_review_state
            BEGIN
                SELECT RAISE(ABORT, 'test rollback');
            END;
            """);

        Assert.ThrowsExactly<LocalStorageException>(() =>
            Store.CompleteReview(
                review.Id,
                Utc(2026, 10, 19, 10, 1),
                ReviewOutcome.Good));

        Assert.AreEqual(
            new CardReviewState(cards[0].Id, 0, Utc(2026, 10, 19, 9), null),
            Store.GetReviewState(cards[0].Id));
        var storedEvent = Store.GetReviewEvents(package.Id).Single();
        Assert.IsNull(storedEvent.Outcome);
        Assert.IsNull(storedEvent.AnsweredAt);
        Assert.IsNull(storedEvent.LevelAfter);
        Assert.IsNull(storedEvent.DueAtAfter);
    }

    [TestMethod]
    public void CompleteReview_RollsBackReviewStateWhenEventFinalizationFails()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = Store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        ExecuteSql("""
            CREATE TRIGGER reject_review_event_update
            BEFORE UPDATE ON review_events
            BEGIN
                SELECT RAISE(ABORT, 'test rollback');
            END;
            """);

        Assert.ThrowsExactly<LocalStorageException>(() =>
            Store.CompleteReview(
                review.Id,
                Utc(2026, 10, 19, 10, 1),
                ReviewOutcome.Good));

        Assert.AreEqual(
            new CardReviewState(cards[0].Id, 0, Utc(2026, 10, 19, 9), null),
            Store.GetReviewState(cards[0].Id));
        var storedEvent = Store.GetReviewEvents(package.Id).Single();
        Assert.IsNull(storedEvent.Outcome);
        Assert.IsNull(storedEvent.AnsweredAt);
        Assert.IsNull(storedEvent.LevelAfter);
        Assert.IsNull(storedEvent.DueAtAfter);
    }

    [TestMethod]
    public void CompleteReview_RejectsRepeatedFinalizationAndUnknownEvents()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = Store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        var answeredAt = Utc(2026, 10, 19, 10, 1);
        Store.CompleteReview(review.Id, answeredAt, ReviewOutcome.Again);

        Assert.ThrowsExactly<LocalStorageException>(() =>
            Store.CompleteReview(review.Id, answeredAt, ReviewOutcome.Good));
        Assert.ThrowsExactly<LocalStorageException>(() =>
            Store.CompleteReview(Guid.NewGuid().ToString("D"), answeredAt, ReviewOutcome.Good));
        Assert.AreEqual(ReviewOutcome.Again, Store.GetReviewEvents(package.Id).Single().Outcome);
    }

    [TestMethod]
    public void CompleteReview_PassedAndNoResultPreserveReviewState()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var firstReview = Store.StartReview(cards[0].Id, Utc(2026, 10, 19, 9));
        var firstAnsweredAt = Utc(2026, 10, 19, 9, 30);
        Store.CompleteReview(firstReview.Id, firstAnsweredAt, ReviewOutcome.Good);
        var baseline = new CardReviewState(
            cards[0].Id,
            1,
            firstAnsweredAt.AddHours(1),
            firstAnsweredAt);

        var passed = Store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        var passedResult = Store.CompleteReview(
            passed.Id,
            Utc(2026, 10, 19, 10, 1),
            ReviewOutcome.Passed);
        Assert.AreEqual(baseline, Store.GetReviewState(cards[0].Id));
        Assert.AreEqual(baseline.Level, passedResult.LevelAfter);
        Assert.AreEqual(baseline.DueAt, passedResult.DueAtAfter);

        var noResult = Store.StartReview(cards[0].Id, Utc(2026, 10, 19, 11));
        var noResultEvent = Store.CompleteReview(
            noResult.Id,
            Utc(2026, 10, 19, 11, 1),
            ReviewOutcome.NoResult);
        Assert.AreEqual(baseline, Store.GetReviewState(cards[0].Id));
        Assert.AreEqual(baseline.Level, noResultEvent.LevelAfter);
        Assert.AreEqual(baseline.DueAt, noResultEvent.DueAtAfter);
        CollectionAssert.AreEqual(
            new[] { ReviewOutcome.Good, ReviewOutcome.Passed, ReviewOutcome.NoResult },
            Store.GetReviewEvents(package.Id).Select(item => item.Outcome!.Value).ToArray());
    }

    [TestMethod]
    public void CompleteReview_UsesEachAnswerTimeForItsOwnDueDate()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var first = Store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        var second = Store.StartReview(cards[1].Id, Utc(2026, 10, 19, 10, 1));
        var firstAnsweredAt = Utc(2026, 10, 19, 10, 5);
        var secondAnsweredAt = Utc(2026, 10, 19, 10, 9);

        var firstResult = Store.CompleteReview(
            first.Id,
            firstAnsweredAt,
            ReviewOutcome.Good);
        var secondResult = Store.CompleteReview(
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
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var alreadyCompleted = Store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        Store.CompleteReview(
            alreadyCompleted.Id,
            Utc(2026, 10, 19, 10, 1),
            ReviewOutcome.Good);
        var openReview = Store.StartReview(cards[1].Id, Utc(2026, 10, 19, 11));
        var originalState = Store.GetReviewState(cards[1].Id);
        Assert.IsNotNull(originalState);
        var recoveredAt = new DateTimeOffset(
            2026, 10, 19, 14, 0, 0, TimeSpan.FromHours(2));
        var reopenedDatabase = new LocalDatabase(DatabaseFilePath);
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
}
