using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class LocalStoreCardTests : LocalStoreTestBase
{
    [TestMethod]
    [DataRow(0)]
    [DataRow(3)]
    [DataRow(5)]
    [DataRow(12)]
    public void UpdateCard_ReviewLevel_PersistsWithoutChangingScheduleOrHistory(int level)
    {
        var (package, cards) = CreatePackageData(1);
        Store.CreatePackage(package, cards, package.CreatedAt);
        var review = Store.StartReview(cards[0].Id, Utc(2026, 10, 20, 10));
        Store.CompleteReview(review.Id, Utc(2026, 10, 20, 10, 5), ReviewOutcome.Good);
        var originalState = Store.GetReviewState(cards[0].Id)!;
        var originalEvents = Store.GetReviewEvents(package.Id).ToArray();

        Assert.IsTrue(Store.UpdateCard(cards[0].Id,
            new CardContent("Edited question", "Edited answer", null, null, []), level));

        var reopened = new LocalStore(new LocalDatabase(DatabaseFilePath));
        Assert.AreEqual(originalState with { Level = level }, reopened.GetReviewState(cards[0].Id));
        Assert.AreEqual(level, reopened.GetCards(package.Id).Single().ReviewLevel);
        Assert.AreEqual("Edited answer", reopened.GetCards(package.Id).Single().Answer);
        CollectionAssert.AreEqual(originalEvents, reopened.GetReviewEvents(package.Id).ToArray());
    }

    [TestMethod]
    [DataRow(-1)]
    public void UpdateCard_InvalidReviewLevel_RejectsWithoutChangingContent(int level)
    {
        var (package, cards) = CreatePackageData(1);
        Store.CreatePackage(package, cards, package.CreatedAt);
        var exception = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            Store.UpdateCard(cards[0].Id,
                new CardContent("Rejected", "Rejected", null, null, []), level));

        Assert.AreEqual("reviewLevel", exception.ParamName);
        Assert.AreEqual(cards[0].Question, Store.GetCards(package.Id).Single().Question);
        Assert.AreEqual(0, Store.GetReviewState(cards[0].Id)!.Level);
    }

    [TestMethod]
    public void UpdateCard_ReviewLevelStorageFailure_RollsBackContentAndLevel()
    {
        var (package, cards) = CreatePackageData(1);
        Store.CreatePackage(package, cards, package.CreatedAt);
        ExecuteSql("""
            CREATE TRIGGER reject_review_level
            BEFORE UPDATE OF level ON card_review_state
            BEGIN
                SELECT RAISE(ABORT, 'level rejected');
            END;
            """);

        Assert.ThrowsExactly<LocalStorageException>(() => Store.UpdateCard(cards[0].Id,
            new CardContent("Rejected", "Rejected", null, null, []), 5));

        Assert.AreEqual(cards[0].Question, Store.GetCards(package.Id).Single().Question);
        Assert.AreEqual(0, Store.GetReviewState(cards[0].Id)!.Level);
        Assert.AreEqual(package.UpdatedAt, Store.GetPackage(package.Id)!.UpdatedAt);
    }

    [TestMethod]
    public void CreateCard_PersistsCardWithInitialReviewState()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        var importedAt = Utc(2026, 10, 19, 9);
        Store.CreatePackage(package, cards, importedAt);
        var createdAt = Utc(2026, 10, 20, 10);

        var created = Store.CreateCard(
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
            Store.GetReviewState(created.Id));
        Assert.AreEqual(
            created.Id,
            Store.GetNextReviewCardId(
                package.Id,
                createdAt,
                excludedCardIds: new HashSet<string>(StringComparer.Ordinal) { cards[0].Id }));

        var reopenedStore = new LocalStore(new LocalDatabase(DatabaseFilePath));
        var persisted = reopenedStore.GetCards(package.Id).Single(card => card.Id == created.Id);
        Assert.AreEqual(created.Id, persisted.Id);
        Assert.AreEqual(createdAt, reopenedStore.GetPackage(package.Id)!.UpdatedAt);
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
    public void CreateAndUpdateCard_ImageOnlyQuestionPersistsAndCanBeRemoved()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        Store.DeleteCard(package.Id, cards[0].Id);
        var image = CardImageTestData.Png;

        var created = Store.CreateCard(
            package.Id,
            new CardContent("", "Answer", null, null, [])
            {
                ImageData = image,
                AnswerImageData = image
            },
            Utc(2026, 10, 20, 10));
        var reopenedStore = new LocalStore(new LocalDatabase(DatabaseFilePath));
        var persisted = reopenedStore.GetCards(package.Id).Single();

        Assert.AreEqual(string.Empty, persisted.Question);
        CollectionAssert.AreEqual(image, persisted.ImageData);
        CollectionAssert.AreEqual(image, persisted.AnswerImageData);

        Assert.IsTrue(reopenedStore.UpdateCard(
            created.Id,
            new CardContent("Text question", "Updated answer", null, null, [])));
        persisted = reopenedStore.GetCards(package.Id).Single();

        Assert.AreEqual("Text question", persisted.Question);
        Assert.IsNull(persisted.ImageData);
        Assert.IsNull(persisted.AnswerImageData);
        Assert.AreEqual("Updated answer", persisted.Answer);
    }

    [TestMethod]
    public void CreateCard_StorageFailureRollsBackCardAndReviewState()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        ExecuteSql("""
            CREATE TRIGGER reject_card_review_state
            BEFORE INSERT ON card_review_state
            WHEN NEW.level = 0
            BEGIN
                SELECT RAISE(ABORT, 'review state rejected');
            END;
            """);

        Assert.ThrowsExactly<LocalStorageException>(() => Store.CreateCard(
            package.Id,
            new CardContent("New question", "New answer", null, null, []),
            Utc(2026, 10, 20, 10)));

        Assert.HasCount(1, Store.GetCards(package.Id));
        Assert.AreEqual(package.UpdatedAt, Store.GetPackage(package.Id)!.UpdatedAt);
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
        Store.CreatePackage(package, cards, importedAt);
        var review = Store.StartReview(cards[0].Id, Utc(2026, 10, 20, 10));
        Store.CompleteReview(review.Id, Utc(2026, 10, 20, 10, 5), ReviewOutcome.Good);
        var originalCard = Store.GetCards(package.Id).Single();
        var originalState = Store.GetReviewState(originalCard.Id);
        var originalEvents = Store.GetReviewEvents(package.Id);
        var beforeUpdate = DateTimeOffset.UtcNow;

        Assert.IsTrue(Store.UpdateCard(
            originalCard.Id,
            new CardContent(
                "Question corrigée",
                "Réponse corrigée",
                "Nouvelle explication",
                "en-GB",
                ["updated", "new"])));

        var reopenedStore = new LocalStore(new LocalDatabase(DatabaseFilePath));
        Assert.IsInRange(beforeUpdate, DateTimeOffset.UtcNow,
            reopenedStore.GetPackage(package.Id)!.UpdatedAt);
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
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = Store.StartReview(cards[0].Id, Utc(2026, 10, 20, 10));
        Store.CompleteReview(review.Id, Utc(2026, 10, 20, 10, 5), ReviewOutcome.Good);
        var originalCard = Store.GetCards(package.Id).Single();
        var originalState = Store.GetReviewState(originalCard.Id);
        var originalEvents = Store.GetReviewEvents(package.Id);
        ExecuteSql("""
            CREATE TRIGGER reject_card_tag
            BEFORE INSERT ON card_tags
            WHEN NEW.tag = 'rejected'
            BEGIN
                SELECT RAISE(ABORT, 'tag rejected');
            END;
            """);

        Assert.ThrowsExactly<LocalStorageException>(() => Store.UpdateCard(
            originalCard.Id,
            new CardContent("Unsaved question", "Unsaved answer", null, null, ["rejected"])));

        var unchanged = Store.GetCards(package.Id).Single();
        Assert.AreEqual(package.UpdatedAt, Store.GetPackage(package.Id)!.UpdatedAt);
        Assert.AreEqual(originalCard.Id, unchanged.Id);
        Assert.AreEqual(originalCard.Question, unchanged.Question);
        Assert.AreEqual(originalCard.Answer, unchanged.Answer);
        Assert.AreEqual(originalCard.Explanation, unchanged.Explanation);
        Assert.AreEqual(originalCard.Language, unchanged.Language);
        CollectionAssert.AreEqual(originalCard.Tags.ToArray(), unchanged.Tags.ToArray());
        Assert.AreEqual(originalState, Store.GetReviewState(originalCard.Id));
        CollectionAssert.AreEqual(originalEvents.ToArray(), Store.GetReviewEvents(package.Id).ToArray());
    }

    [TestMethod]
    public void UpdateCard_InvalidContentLeavesPersistedCardUnchanged()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var original = Store.GetCards(package.Id).Single();

        Assert.ThrowsExactly<ArgumentException>(() => Store.UpdateCard(
            original.Id,
            new CardContent(" ", "Invalid answer", null, null, [])));

        var unchanged = Store.GetCards(package.Id).Single();
        Assert.AreEqual(original.Id, unchanged.Id);
        Assert.AreEqual(original.Question, unchanged.Question);
        Assert.AreEqual(original.Answer, unchanged.Answer);
        CollectionAssert.AreEqual(original.Tags.ToArray(), unchanged.Tags.ToArray());
    }

    [TestMethod]
    public void UpdateCard_MissingCardReturnsFalse()
    {
        Assert.IsFalse(Store.UpdateCard(
            Guid.NewGuid().ToString("D"),
            new CardContent("Question", "Answer", null, null, [])));
        Assert.IsEmpty(Store.GetPackages());
    }

    [TestMethod]
    public void UpdateCard_DuringOpenReviewDoesNotCreateAnotherReviewEvent()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var openReview = Store.StartReview(cards[0].Id, Utc(2026, 10, 20, 10));
        var stateBeforeUpdate = Store.GetReviewState(cards[0].Id);

        Assert.IsTrue(Store.UpdateCard(
            cards[0].Id,
            new CardContent("Corrected question", "Corrected answer", null, null, [])));

        var eventsAfterUpdate = Store.GetReviewEvents(package.Id);
        Assert.HasCount(1, eventsAfterUpdate);
        Assert.AreEqual(openReview, eventsAfterUpdate.Single());
        Assert.AreEqual(stateBeforeUpdate, Store.GetReviewState(cards[0].Id));
    }

    [TestMethod]
    public void DeleteCard_RemovesOnlyTargetCardAndRecalculatesHistoryAndStatistics()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);
        var (otherPackage, otherCards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        Store.CreatePackage(otherPackage, otherCards, Utc(2026, 10, 19, 9));
        var targetReview = Store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        Store.CompleteReview(targetReview.Id, Utc(2026, 10, 19, 10, 1), ReviewOutcome.Good);
        var retainedReview = Store.StartReview(cards[1].Id, Utc(2026, 10, 19, 11));
        Store.CompleteReview(retainedReview.Id, Utc(2026, 10, 19, 11, 1), ReviewOutcome.Hard);
        var otherReview = Store.StartReview(otherCards[0].Id, Utc(2026, 10, 19, 12));
        Store.CompleteReview(otherReview.Id, Utc(2026, 10, 19, 12, 1), ReviewOutcome.Easy);

        var beforeDeletion = DateTimeOffset.UtcNow;
        Assert.IsTrue(Store.DeleteCard(package.Id, cards[0].Id));

        var modifiedPackage = Store.GetPackage(package.Id)!;
        Assert.IsInRange(beforeDeletion, DateTimeOffset.UtcNow, modifiedPackage.UpdatedAt);
        Assert.AreEqual(package with { UpdatedAt = modifiedPackage.UpdatedAt }, modifiedPackage);
        Assert.AreEqual(otherPackage, Store.GetPackage(otherPackage.Id));
        Assert.HasCount(1, Store.GetCards(package.Id));
        Assert.AreEqual(cards[1].Id, Store.GetCards(package.Id).Single().Id);
        Assert.IsNull(Store.GetReviewState(cards[0].Id));
        Assert.AreEqual(0, QueryInt32(
            "SELECT COUNT(*) FROM card_tags WHERE card_id = $card_id;",
            ("$card_id", cards[0].Id)));
        Assert.AreEqual(0, QueryInt32(
            "SELECT COUNT(*) FROM review_events WHERE card_id = $card_id;",
            ("$card_id", cards[0].Id)));
        Assert.AreEqual(retainedReview.Id, Store.GetReviewEvents(package.Id).Single().Id);
        Assert.AreEqual(otherReview.Id, Store.GetReviewEvents(otherPackage.Id).Single().Id);
        Assert.AreEqual(1, Store.GetPackageSummaries().Single(
            summary => summary.Package.Id == package.Id).CardCount);

        var statistics = Store.GetReviewStatistics(package.Id, Utc(2026, 10, 20, 9));
        Assert.AreEqual(1, statistics.Presented);
        Assert.AreEqual(0, statistics.Good);
        Assert.AreEqual(1, statistics.Hard);

        Assert.ThrowsExactly<LocalStorageException>(() =>
            Store.CompleteReview(
                targetReview.Id,
                Utc(2026, 10, 19, 10, 2),
                ReviewOutcome.Easy));
        Assert.AreEqual(retainedReview.Id, Store.GetReviewEvents(package.Id).Single().Id);
    }

    [TestMethod]
    public void DeleteCard_LastCardLeavesPackageAndRemovesItsHistory()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = Store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));

        Assert.IsTrue(Store.DeleteCard(package.Id, cards[0].Id));

        var modifiedPackage = Store.GetPackage(package.Id)!;
        Assert.IsGreaterThan(package.UpdatedAt, modifiedPackage.UpdatedAt);
        Assert.AreEqual(package with { UpdatedAt = modifiedPackage.UpdatedAt }, modifiedPackage);
        Assert.IsEmpty(Store.GetCards(package.Id));
        Assert.IsEmpty(Store.GetReviewEvents(package.Id));
        Assert.IsNull(Store.GetReviewState(cards[0].Id));
        Assert.IsNull(Store.GetNextReviewCardId(package.Id, Utc(2026, 10, 19, 10)));
        Assert.ThrowsExactly<LocalStorageException>(() =>
            Store.CompleteReview(
                review.Id,
                Utc(2026, 10, 19, 10, 1),
                ReviewOutcome.Good));
        Assert.ThrowsExactly<LocalStorageException>(() =>
            Store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10, 2)));
    }

    [TestMethod]
    public void DeleteCard_ReturnsFalseWhenCardIsOutsideTheRequestedPackage()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        var (otherPackage, otherCards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        Store.CreatePackage(otherPackage, otherCards, Utc(2026, 10, 19, 9));

        Assert.IsFalse(Store.DeleteCard(package.Id, otherCards[0].Id));

        Assert.HasCount(1, Store.GetCards(package.Id));
        Assert.HasCount(1, Store.GetCards(otherPackage.Id));
    }

    [TestMethod]
    public void DeleteCard_RejectsBlankIdentifiers()
    {
        Assert.ThrowsExactly<ArgumentException>(() => Store.DeleteCard(" ", Guid.NewGuid().ToString("D")));
        Assert.ThrowsExactly<ArgumentException>(() => Store.DeleteCard(Guid.NewGuid().ToString("D"), " "));
    }

    [TestMethod]
    public void DeleteCard_RollsBackCardProgressAndHistoryWhenCascadeFails()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = Store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        ExecuteSql("""
            CREATE TRIGGER reject_review_event_delete
            BEFORE DELETE ON review_events
            BEGIN
                SELECT RAISE(ABORT, 'test rollback');
            END;
            """);

        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.DeleteCard(package.Id, cards[0].Id));

        Assert.AreEqual(package, Store.GetPackage(package.Id));
        Assert.HasCount(2, Store.GetCards(package.Id));
        Assert.IsNotNull(Store.GetReviewState(cards[0].Id));
        Assert.AreEqual(2, QueryInt32(
            "SELECT COUNT(*) FROM card_tags WHERE card_id = $card_id;",
            ("$card_id", cards[0].Id)));
        Assert.AreEqual(review.Id, Store.GetReviewEvents(package.Id).Single().Id);
    }
}
