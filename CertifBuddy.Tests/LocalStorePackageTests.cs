using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class LocalStorePackageTests : LocalStoreTestBase
{
    [TestMethod]
    public void GetPackageSummaries_ReturnsEveryPackageWithItsCardCount()
    {
        Assert.IsEmpty(Store.GetPackageSummaries());
        var (firstPackage, firstCards) = CreatePackageData(cardCount: 2);
        var (secondPackage, secondCards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(firstPackage, firstCards, Utc(2026, 10, 19, 9));
        Store.CreatePackage(secondPackage, secondCards, Utc(2026, 10, 19, 9));

        var summaries = Store.GetPackageSummaries();

        Assert.HasCount(2, summaries);
        Assert.AreEqual(2, summaries.Single(summary => summary.Package.Id == firstPackage.Id).CardCount);
        Assert.AreEqual(1, summaries.Single(summary => summary.Package.Id == secondPackage.Id).CardCount);
        Assert.AreEqual(firstPackage, summaries.Single(summary => summary.Package.Id == firstPackage.Id).Package);
    }

    [TestMethod]
    public void GetPackagesAndSummaries_ReturnPackagesInAlphabeticalOrder()
    {
        var packageNames = new[] { "Zulu", "beta", "Alpha" };
        foreach (var name in packageNames)
        {
            var (package, cards) = CreatePackageData(cardCount: 1);
            Store.CreatePackage(package with { Name = name }, cards, Utc(2026, 10, 19, 9));
        }

        var expectedNames = new[] { "Alpha", "beta", "Zulu" };

        CollectionAssert.AreEqual(
            expectedNames,
            Store.GetPackages().Select(package => package.Name).ToArray());
        CollectionAssert.AreEqual(
            expectedNames,
            Store.GetPackageSummaries().Select(summary => summary.Package.Name).ToArray());
    }

    [TestMethod]
    public void RenamePackage_TrimsValidNamesAndRejectsNamesOutsideOneToOneHundredCharacters()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));

        Assert.IsTrue(Store.RenamePackage(package.Id, "  x  "));
        Assert.AreEqual("x", Store.GetPackage(package.Id)!.Name);
        Assert.IsTrue(Store.RenamePackage(package.Id, $"  {new string('n', 100)}  "));
        Assert.AreEqual(new string('n', 100), Store.GetPackage(package.Id)!.Name);

        Assert.ThrowsExactly<ArgumentException>(() => Store.RenamePackage(package.Id, "   "));
        Assert.ThrowsExactly<ArgumentException>(
            () => Store.RenamePackage(package.Id, new string('n', 101)));
        Assert.AreEqual(new string('n', 100), Store.GetPackage(package.Id)!.Name);

        var reopenedDatabase = new LocalDatabase(DatabaseFilePath);
        reopenedDatabase.Initialize();
        Assert.AreEqual(new string('n', 100), new LocalStore(reopenedDatabase).GetPackage(package.Id)!.Name);
    }

    [TestMethod]
    public void RenamePackage_UsesUnicodeCharacterCountConsistentWithSqlite()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var oneHundredCharacters = string.Concat(Enumerable.Repeat("😀", 100));

        Assert.IsTrue(Store.RenamePackage(package.Id, oneHundredCharacters));
        Assert.AreEqual(oneHundredCharacters, Store.GetPackage(package.Id)!.Name);
        Assert.ThrowsExactly<ArgumentException>(
            () => Store.RenamePackage(package.Id, string.Concat(oneHundredCharacters, "😀")));
    }

    [TestMethod]
    public void DeletePackage_RemovesOnlyTargetAndItsCardsTagsReviewStatesAndEvents()
    {
        var (deletedPackage, deletedCards) = CreatePackageData(cardCount: 2);
        var (retainedPackage, retainedCards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(deletedPackage, deletedCards, Utc(2026, 10, 19, 9));
        Store.CreatePackage(retainedPackage, retainedCards, Utc(2026, 10, 19, 9));
        Store.StartReview(deletedCards[0].Id, Utc(2026, 10, 19, 10));
        Store.StartReview(retainedCards[0].Id, Utc(2026, 10, 19, 10));
        Store.SaveSettings(AppSettings.Default with
        {
            ActivePackageId = deletedPackage.Id,
            AssistantEnabled = true
        });

        Assert.IsTrue(Store.DeletePackage(deletedPackage.Id));

        Assert.IsNull(Store.GetPackage(deletedPackage.Id));
        Assert.IsEmpty(Store.GetCards(deletedPackage.Id));
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM card_tags WHERE card_id IN ($first, $second);",
            ("$first", deletedCards[0].Id), ("$second", deletedCards[1].Id)));
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM card_review_state WHERE card_id IN ($first, $second);",
            ("$first", deletedCards[0].Id), ("$second", deletedCards[1].Id)));
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM review_events WHERE card_id IN ($first, $second);",
            ("$first", deletedCards[0].Id), ("$second", deletedCards[1].Id)));
        Assert.AreEqual(retainedPackage, Store.GetPackage(retainedPackage.Id));
        Assert.HasCount(1, Store.GetCards(retainedPackage.Id));
        Assert.HasCount(1, Store.GetReviewEvents(retainedPackage.Id));
        Assert.AreEqual(AppSettings.Default with
        {
            ActivePackageId = null,
            AssistantEnabled = false
        }, Store.GetSettings());

        var reopenedDatabase = new LocalDatabase(DatabaseFilePath);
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
        Store.CreatePackage(activePackage, activeCards, Utc(2026, 10, 19, 9));
        Store.CreatePackage(otherPackage, otherCards, Utc(2026, 10, 19, 9));
        var activeSettings = AppSettings.Default with
        {
            ActivePackageId = activePackage.Id,
            AssistantEnabled = true
        };
        Store.SaveSettings(activeSettings);

        Assert.IsTrue(Store.DeletePackage(otherPackage.Id));

        Assert.AreEqual(activeSettings, Store.GetSettings());
        Assert.AreEqual(activePackage, Store.GetPackage(activePackage.Id));
        Assert.IsNull(Store.GetPackage(otherPackage.Id));
    }

    [TestMethod]
    public void CreatePackage_PersistsCardsTagsAndInitialReviewStatesInPositionOrder()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);

        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));

        CollectionAssert.AreEqual(new[] { package }, Store.GetPackages().ToArray());
        var storedCards = Store.GetCards(package.Id);
        CollectionAssert.AreEqual(new[] { "Question 0", "Question 1" }, storedCards.Select(card => card.Question).ToArray());
        CollectionAssert.AreEqual(new[] { "first", "second" }, storedCards[0].Tags.ToArray());
        CollectionAssert.AreEqual(new[] { "last" }, storedCards[1].Tags.ToArray());
        foreach (var card in storedCards)
        {
            Assert.AreEqual(new CardReviewState(
                card.Id,
                0,
                Utc(2026, 10, 19, 9),
                null), Store.GetReviewState(card.Id));
        }
    }

    [TestMethod]
    public void CreatePackage_RejectsEmptyAndOversizedPackagesWithoutWriting()
    {
        var (package, _) = CreatePackageData(cardCount: 1);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => Store.CreatePackage(package, Array.Empty<CardRecord>(), Utc(2026, 10, 19, 9)));

        var tooManyCards = Enumerable.Range(0, 5001)
            .Select(position => CreateCard(package.Id, position))
            .ToArray();
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => Store.CreatePackage(package, tooManyCards, Utc(2026, 10, 19, 9)));
        Assert.IsEmpty(Store.GetPackages());
    }

    [TestMethod]
    public void CreatePackage_RollsBackPackageAndCardsWhenOneCardViolatesConstraints()
    {
        var (package, cards) = CreatePackageData(cardCount: 2);
        var invalidCards = cards
            .Select(card => card.Position == 1 ? card with { Position = 0 } : card)
            .ToArray();

        Assert.ThrowsExactly<LocalStorageException>(
            () => Store.CreatePackage(package, invalidCards, Utc(2026, 10, 19, 9)));

        Assert.IsEmpty(Store.GetPackages());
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
                () => Store.CreatePackage(invalidPackage, cards, Utc(2026, 10, 19, 9)));
        }

        Assert.IsEmpty(Store.GetPackages());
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

        Store.CreatePackage(offsetPackage, cards, importedAt);

        Assert.AreEqual(Utc(2026, 10, 19, 8), Store.GetPackage(package.Id)!.CreatedAt);
        Assert.AreEqual(Utc(2026, 10, 19, 9), Store.GetPackage(package.Id)!.UpdatedAt);
        Assert.AreEqual(Utc(2026, 10, 19, 10), Store.GetReviewState(cards[0].Id)!.DueAt);
        Assert.AreEqual(TimeSpan.Zero, Store.GetPackage(package.Id)!.CreatedAt.Offset);
    }

    [TestMethod]
    public void DeletePackage_CascadesCardsTagsReviewStateEventsAndClearsSelection()
    {
        var (package, cards) = CreatePackageData(cardCount: 1);
        Store.CreatePackage(package, cards, Utc(2026, 10, 19, 9));
        var review = Store.StartReview(cards[0].Id, Utc(2026, 10, 19, 10));
        Store.SaveSettings(AppSettings.Default with { ActivePackageId = package.Id });

        Assert.IsTrue(Store.DeletePackage(package.Id));

        Assert.IsNull(Store.GetPackage(package.Id));
        Assert.IsEmpty(Store.GetCards(package.Id));
        Assert.IsNull(Store.GetReviewState(cards[0].Id));
        Assert.IsEmpty(Store.GetReviewEvents(package.Id));
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM card_tags WHERE card_id = $id;", ("$id", cards[0].Id)));
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM review_events WHERE id = $id;", ("$id", review.Id)));
        Assert.IsNull(Store.GetSettings().ActivePackageId);
        Assert.IsFalse(Store.DeletePackage(package.Id));
    }

    [TestMethod]
    public void CreatePackages_WhenOneInsertFails_RollsBackTheWholeBatch()
    {
        var first = CreatePackageData(1);
        var duplicate = CreatePackageData(1);
        var duplicatePackage = duplicate.Package with { Id = first.Package.Id };
        var duplicateCards = duplicate.Cards
            .Select(card => card with { PackageId = duplicatePackage.Id })
            .ToArray();
        var importedAt = first.Package.CreatedAt;

        Assert.ThrowsExactly<LocalStorageException>(() => Store.CreatePackages(
        [
            new PackageImportRecords(first.Package, first.Cards, importedAt),
            new PackageImportRecords(duplicatePackage, duplicateCards, importedAt)
        ]));

        Assert.IsEmpty(Store.GetPackages());
        Assert.AreEqual(0, QueryInt32("SELECT COUNT(*) FROM cards;"));
    }
}
