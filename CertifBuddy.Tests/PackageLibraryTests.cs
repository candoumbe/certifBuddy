using System.Diagnostics;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class PackageLibraryTests : LocalStoreTestBase
{
    private static string PackageDirectory =>
        Path.Combine(AppContext.BaseDirectory, "Assets", "DefaultPackages");

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void BundledDecks_LiteralFieldsUseMinimalEscaping()
    {
        foreach (var path in Directory.GetFiles(PackageDirectory, "*.bdeck"))
        {
            var deck = BdeckSerializer.Read(File.ReadAllBytes(path));
            foreach (var card in deck.Cards)
            {
                foreach (var text in new[] { card.Instructions, card.Question, card.Answer })
                {
                    if (text is null)
                    {
                        continue;
                    }

                    var tokens = DeckMarkdown.Parse(text);
                    if (tokens.Any(token => token.Kind != DeckMarkdownKind.Text || token.Bold || token.Italic))
                    {
                        continue;
                    }

                    var literal = string.Concat(tokens.Select(token => token.Value));
                    Assert.AreEqual(DeckText.Escape(literal, keepLists: false, slots: false), text,
                        $"{Path.GetFileName(path)} / {card.Uid}");
                }
            }
        }
    }

    [TestMethod]
    public void Load_ReturnsEveryBundledPackageInFileOrderWithoutTouchingTheStore()
    {
        var packageFiles = Directory.GetFiles(PackageDirectory, "*.bdeck")
            .Order(StringComparer.Ordinal)
            .ToArray();

        var stopwatch = Stopwatch.StartNew();
        var packages = new PackageLibrary(PackageDirectory).Load();
        TestContext.WriteLine($"Library loaded in {stopwatch.ElapsedMilliseconds} ms.");

        Assert.HasCount(39, packages);
        Assert.HasCount(7700, packages.SelectMany(package => package.Package.Cards));
        CollectionAssert.AreEqual(
            packageFiles.Select(Path.GetFileNameWithoutExtension).ToArray(),
            packages.Select(package => package.Id).ToArray());
        Assert.AreEqual("AB-400 Microsoft Power Platform Developer", packages[0].Title);
        Assert.AreEqual(packages[0].Package.Cards.Count, packages[0].CardCount);
        Assert.IsEmpty(Store.GetPackages());
    }

    [TestMethod]
    public void Load_WhenAnyBundledFileIsInvalid_Throws()
    {
        var packageDirectory = Path.Combine(TestDirectory, "invalid-library");
        Directory.CreateDirectory(packageDirectory);
        File.WriteAllBytes(
            Path.Combine(packageDirectory, "01-valid.bdeck"),
            BdeckSerializer.Write(LegacyDeckConverter.Convert(
                System.Text.Encoding.UTF8.GetBytes(PackageImportTemplate.CreateJson()))));
        File.WriteAllText(Path.Combine(packageDirectory, "02-invalid.bdeck"), "{}");

        Assert.ThrowsExactly<PackageImportException>(
            () => new PackageLibrary(packageDirectory).Load());
    }

    [TestMethod]
    public void Load_WhenDirectoryIsMissing_Throws()
    {
        Assert.ThrowsExactly<DirectoryNotFoundException>(
            () => new PackageLibrary(Path.Combine(TestDirectory, "missing")).Load());
    }

    [TestMethod]
    public void Download_CopiesEveryCardAndLinksThePackageToItsLibraryEntry()
    {
        var libraryPackage = new PackageLibrary(PackageDirectory).Load()[4];
        var downloadedAt = Utc(2026, 11, 5, 13);

        var created = PackageLibrary.Download(Store, libraryPackage, downloadedAt);

        var stored = Store.GetPackages().Single();
        Assert.AreEqual(created.Id, stored.Id);
        Assert.AreEqual(libraryPackage.Title, stored.Name);
        var storedCards = Store.GetCards(stored.Id);
        Assert.HasCount(libraryPackage.CardCount, storedCards);
        for (var index = 0; index < storedCards.Count; index++)
        {
            var expected = libraryPackage.Package.Cards[index];
            Assert.AreEqual(expected.Question, storedCards[index].Question);
            Assert.AreEqual(expected.Answer, storedCards[index].Answer);
            Assert.AreEqual(expected.Explanation, storedCards[index].Explanation);
            Assert.AreEqual(expected.Type, storedCards[index].Type);
            CollectionAssert.AreEqual(expected.Tags.ToArray(), storedCards[index].Tags.ToArray());
            CollectionAssert.AreEqual(expected.Choices.ToArray(), storedCards[index].Choices.ToArray());
        }

        Assert.AreEqual(stored.Id, Store.GetLibraryPackageLinks()[libraryPackage.Id]);
    }

    [TestMethod]
    public void Download_KeepsTheLinkAfterRenameAndReleasesItWhenThePackageIsDeleted()
    {
        var libraryPackage = new PackageLibrary(PackageDirectory).Load()[0];
        var created = PackageLibrary.Download(Store, libraryPackage, Utc(2026, 11, 5, 13));

        Assert.IsTrue(Store.RenamePackage(created.Id, "Mon paquet"));
        Assert.AreEqual(created.Id, Store.GetLibraryPackageLinks()[libraryPackage.Id]);

        Assert.IsTrue(Store.DeletePackage(created.Id));
        Assert.IsEmpty(Store.GetLibraryPackageLinks());
        var downloadedAgain = PackageLibrary.Download(Store, libraryPackage, Utc(2026, 11, 5, 14));
        Assert.AreEqual(downloadedAgain.Id, Store.GetLibraryPackageLinks()[libraryPackage.Id]);
    }

    [TestMethod]
    public void Download_WhenTheEntryIsAlreadyDownloaded_RejectsTheDuplicate()
    {
        var libraryPackage = new PackageLibrary(PackageDirectory).Load()[0];
        PackageLibrary.Download(Store, libraryPackage, Utc(2026, 11, 5, 13));

        Assert.ThrowsExactly<LocalStorageException>(
            () => PackageLibrary.Download(Store, libraryPackage, Utc(2026, 11, 5, 14)));

        Assert.HasCount(1, Store.GetPackages());
    }

    [TestMethod]
    public void LinkLibraryPackagesByName_LinksPreviouslySeededPackagesOnlyOnce()
    {
        var seeded = CreatePackageData(1);
        var seededPackage = seeded.Package with { Name = "AZ-900 Microsoft Azure Fundamentals" };
        Store.CreatePackage(
            seededPackage,
            seeded.Cards.Select(card => card with { PackageId = seededPackage.Id }).ToArray(),
            seededPackage.CreatedAt);
        var homonym = CreatePackageData(1);
        var homonymPackage = homonym.Package with
        {
            Name = seededPackage.Name,
            CreatedAt = seededPackage.CreatedAt.AddDays(1)
        };
        Store.CreatePackage(
            homonymPackage,
            homonym.Cards.Select(card => card with { PackageId = homonymPackage.Id }).ToArray(),
            homonymPackage.CreatedAt);
        var unrelated = CreatePackageData(1);
        Store.CreatePackage(unrelated.Package, unrelated.Cards, unrelated.Package.CreatedAt);
        (string, string)[] entries =
        [
            ("09-az-900", "AZ-900 Microsoft Azure Fundamentals"),
            ("29-psm1", "PSM I Professional Scrum Master")
        ];

        Assert.AreEqual(1, Store.LinkLibraryPackagesByName(entries));
        Assert.AreEqual(0, Store.LinkLibraryPackagesByName(entries));

        var links = Store.GetLibraryPackageLinks();
        Assert.HasCount(1, links);
        Assert.AreEqual(seededPackage.Id, links["09-az-900"]);
    }
}
