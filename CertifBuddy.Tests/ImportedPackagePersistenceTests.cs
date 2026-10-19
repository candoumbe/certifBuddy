using System.Text;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class ImportedPackagePersistenceTests
{
    private string _testDirectory = null!;
    private LocalStore _store = null!;

    [TestInitialize]
    public void Initialize()
    {
        _testDirectory = Path.Combine(
            Path.GetTempPath(),
            "CertifBuddy.Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDirectory);
        var database = new LocalDatabase(Path.Combine(_testDirectory, "import.db"));
        database.Initialize();
        _store = new LocalStore(database);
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
    public void CreateRecordsAndPersist_PreservesTitleCardOrderAndTags()
    {
        var parser = new PackageImportParser();
        var importedPackage = parser.Parse(Encoding.UTF8.GetBytes("""
            {"format":"certif-buddy","schemaVersion":1,"title":"  Persisté  ","cards":[
              {"question":"Même question","answer":"Même réponse","tags":[" tag ","TAG"]},
              {"question":"Même question","answer":"Même réponse"}
            ]}
            """));
        var importedAt = new DateTimeOffset(2026, 10, 19, 12, 0, 0, TimeSpan.Zero);
        var records = importedPackage.CreateRecords(importedPackage.Title, importedAt);

        _store.CreatePackage(records.Package, records.Cards, records.ImportedAt);

        Assert.AreEqual("Persisté", records.Package.Name);
        Assert.AreEqual(records.Package.Id, records.Cards[0].PackageId);
        Assert.AreNotEqual(records.Cards[0].Id, records.Cards[1].Id);
        Assert.AreEqual(0, records.Cards[0].Position);
        Assert.AreEqual(1, records.Cards[1].Position);
        Assert.AreEqual(records.Package, _store.GetPackage(records.Package.Id));

        var storedCards = _store.GetCards(records.Package.Id);
        Assert.HasCount(2, storedCards);
        Assert.AreEqual("Même question", storedCards[0].Question);
        Assert.AreEqual("Même question", storedCards[1].Question);
        Assert.AreEqual("Même réponse", storedCards[0].Answer);
        CollectionAssert.AreEqual(new[] { "tag" }, storedCards[0].Tags.ToArray());
        Assert.AreEqual(
            new CardReviewState(storedCards[0].Id, 0, importedAt, null),
            _store.GetReviewState(storedCards[0].Id));
    }

    [TestMethod]
    public void ConfirmedReview_PersistsOnlyCorrectedAndRetainedCards()
    {
        var importedPackage = new PackageImportParser().Parse(Encoding.UTF8.GetBytes("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Vérifié","cards":[
              {"question":"Conservée","answer":"Réponse 1","tags":["premier"]},
              {"question":"","answer":"Réponse corrigée"},
              {"question":"Exclue","answer":"Réponse 3"}
            ]}
            """));
        var review = new PackageImportReview(importedPackage);
        review.Cards[1].Question = "Question corrigée";
        review.Cards[2].IsExcluded = true;
        var importedAt = new DateTimeOffset(2026, 10, 19, 12, 0, 0, TimeSpan.Zero);
        var records = review.CreateRecords("Vérifié", importedAt);

        Assert.IsEmpty(_store.GetPackages());

        _store.CreatePackage(records.Package, records.Cards, records.ImportedAt);

        var storedCards = _store.GetCards(records.Package.Id);
        Assert.HasCount(2, storedCards);
        Assert.AreEqual("Conservée", storedCards[0].Question);
        Assert.AreEqual("Réponse 1", storedCards[0].Answer);
        CollectionAssert.AreEqual(new[] { "premier" }, storedCards[0].Tags.ToArray());
        Assert.AreEqual("Question corrigée", storedCards[1].Question);
        Assert.AreEqual("Réponse corrigée", storedCards[1].Answer);
        Assert.AreEqual(0, storedCards[0].Position);
        Assert.AreEqual(1, storedCards[1].Position);
        Assert.AreEqual(importedAt, _store.GetReviewState(storedCards[0].Id)!.DueAt);
        Assert.AreEqual(importedAt, _store.GetReviewState(storedCards[1].Id)!.DueAt);
        Assert.HasCount(1, _store.GetPackages());
    }

    [TestMethod]
    public void CreateRecords_RejectsInvalidEditedTitle()
    {
        var importedPackage = new PackageImportParser().Parse(Encoding.UTF8.GetBytes("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Valid","cards":[
              {"question":"Q","answer":"A"}
            ]}
            """));

        Assert.ThrowsExactly<ArgumentException>(
            () => importedPackage.CreateRecords("   ", DateTimeOffset.UtcNow));
        Assert.ThrowsExactly<ArgumentException>(
            () => importedPackage.CreateRecords(new string('x', 101), DateTimeOffset.UtcNow));
        Assert.IsEmpty(_store.GetPackages());
    }
}
