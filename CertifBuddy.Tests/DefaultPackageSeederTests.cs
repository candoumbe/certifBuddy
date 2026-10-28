using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class DefaultPackageSeederTests : LocalStoreTestBase
{
    private static string PackageDirectory =>
        Path.Combine(AppContext.BaseDirectory, "Assets", "DefaultPackages");

    [TestMethod]
    public void SeedIfEmpty_ImportsAllBundledPackagesAndQuestions()
    {
        var packageFiles = Directory.GetFiles(PackageDirectory, "*.json")
            .Order(StringComparer.Ordinal)
            .ToArray();
        var expectedPackages = packageFiles
            .Select(path => (Path: path, Package: new PackageImportFileReader().Read(path)))
            .ToArray();

        new DefaultPackageSeeder().SeedIfEmpty(Store, PackageDirectory);

        Assert.HasCount(39, packageFiles);
        Assert.HasCount(7700, expectedPackages.SelectMany(item => item.Package.Cards));
        Assert.HasCount(expectedPackages.Length, Store.GetPackages());
        foreach (var (path, expected) in expectedPackages)
        {
            var storedPackage = Store.GetPackages()
                .Single(package => package.Name == expected.Title);
            var storedCards = Store.GetCards(storedPackage.Id);
            Assert.HasCount(expected.Cards.Count, storedCards, path);
            for (var index = 0; index < expected.Cards.Count; index++)
            {
                Assert.AreEqual(expected.Cards[index].Question, storedCards[index].Question, path);
                Assert.AreEqual(expected.Cards[index].Answer, storedCards[index].Answer, path);
                Assert.AreEqual(expected.Cards[index].Explanation, storedCards[index].Explanation, path);
                Assert.AreEqual(expected.Cards[index].Language, storedCards[index].Language, path);
                CollectionAssert.AreEqual(
                    expected.Cards[index].Tags.ToArray(),
                    storedCards[index].Tags.ToArray(),
                    path);
            }
        }
    }

    [TestMethod]
    public void SeedIfEmpty_WhenPackagesAlreadyExist_PreservesExistingData()
    {
        var data = CreatePackageData(1);
        Store.CreatePackage(data.Package, data.Cards, data.Package.CreatedAt);

        new DefaultPackageSeeder().SeedIfEmpty(Store, PackageDirectory);

        Assert.HasCount(1, Store.GetPackages());
        Assert.AreEqual(data.Package.Name, Store.GetPackages()[0].Name);
        Assert.AreEqual(data.Cards[0].Question, Store.GetCards(data.Package.Id)[0].Question);
    }

    [TestMethod]
    public void SeedIfEmpty_WhenAnyBundledFileIsInvalid_DoesNotPartiallySeed()
    {
        var packageDirectory = Path.Combine(TestDirectory, "invalid-default-packages");
        Directory.CreateDirectory(packageDirectory);
        File.WriteAllText(
            Path.Combine(packageDirectory, "01-valid.json"),
            PackageImportTemplate.CreateJson());
        File.WriteAllText(Path.Combine(packageDirectory, "02-invalid.json"), "{}");

        Assert.ThrowsExactly<PackageImportException>(
            () => new DefaultPackageSeeder().SeedIfEmpty(Store, packageDirectory));

        Assert.IsEmpty(Store.GetPackages());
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
