using System.Text.Json;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class PackageExportSerializerTests : LocalStoreTestBase
{
    [TestMethod]
    public void Serialize_CurrentStoredPackage_ProducesImportableV1WithoutLocalMetadata()
    {
        var data = CreatePackageData(2);
        Store.CreatePackage(data.Package, data.Cards, data.Package.CreatedAt);
        Store.RenamePackage(data.Package.Id, "Renamed package");
        Store.UpdateCard(data.Cards[0].Id, new CardContent(
            "  R\u00e9seau \"DNS\" ?\n", "<script>inert</script> & IPv6",
            "Caf\u00e9 \u2615", "fr-CA", ["r\u00e9seau", "DNS"]));
        var package = Store.GetPackage(data.Package.Id);
        Assert.IsNotNull(package);

        var json = PackageExportSerializer.Serialize(package, Store.GetCards(package.Id));
        var path = Path.Combine(TestDirectory, "export.json");
        File.WriteAllBytes(path, json);
        var imported = new PackageImportParser().Parse(File.ReadAllBytes(path));

        Assert.AreEqual("Renamed package", imported.Title);
        Assert.HasCount(2, imported.Cards);
        Assert.AreEqual("  R\u00e9seau \"DNS\" ?\n", imported.Cards[0].Question);
        Assert.AreEqual("<script>inert</script> & IPv6", imported.Cards[0].Answer);
        Assert.AreEqual("Caf\u00e9 \u2615", imported.Cards[0].Explanation);
        Assert.AreEqual("fr-CA", imported.Cards[0].Language);
        CollectionAssert.AreEqual(new[] { "r\u00e9seau", "DNS" }, imported.Cards[0].Tags.ToArray());
        Assert.AreEqual("Question 1", imported.Cards[1].Question);
        Assert.AreEqual((byte)'{', json[0], "UTF-8 output must not have a BOM.");
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        CollectionAssert.AreEqual(new[] { "format", "schemaVersion", "title", "cards" },
            root.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.AreEqual("certif-buddy", root.GetProperty("format").GetString());
        Assert.AreEqual(1, root.GetProperty("schemaVersion").GetInt32());
        CollectionAssert.AreEqual(new[] { "type", "question", "answer", "explanation", "language", "tags" },
            root.GetProperty("cards")[0].EnumerateObject().Select(property => property.Name).ToArray());
        Assert.AreEqual("Card", root.GetProperty("cards")[0].GetProperty("type").GetString());
        Assert.HasCount(1, Store.GetPackages());
        Assert.AreEqual(data.Cards[0].Id, Store.GetCards(package.Id)[0].Id);
    }

    [TestMethod]
    public void Serialize_AbsentOptionalFields_OmitsNullLanguageAndReimportsDefaults()
    {
        var data = CreatePackageData(1);
        var card = data.Cards[0] with { Explanation = null, Language = null, Tags = [] };

        var json = PackageExportSerializer.Serialize(data.Package, [card]);
        var imported = new PackageImportParser().Parse(json);

        using var document = JsonDocument.Parse(json);
        var exportedCard = document.RootElement.GetProperty("cards")[0];
        Assert.IsFalse(exportedCard.TryGetProperty("language", out _));
        Assert.IsFalse(exportedCard.TryGetProperty("explanation", out _));
        Assert.IsNull(imported.Cards[0].Language);
        Assert.IsNull(imported.Cards[0].Explanation);
        Assert.IsEmpty(imported.Cards[0].Tags);
        Assert.AreEqual("Question 0", imported.Cards[0].Question);
        Assert.AreEqual("Answer 0", imported.Cards[0].Answer);
    }

    [TestMethod]
    public void Serialize_ImageOnlyQuestion_RoundTripsImageBytes()
    {
        var data = CreatePackageData(1);
        var image = CardImageTestData.Png;
        var card = data.Cards[0] with
        {
            Question = string.Empty,
            ImageData = image
        };

        var json = PackageExportSerializer.Serialize(data.Package, [card]);
        var imported = new PackageImportParser().Parse(json);
        using var document = JsonDocument.Parse(json);

        Assert.AreEqual(Convert.ToBase64String(image),
            document.RootElement.GetProperty("cards")[0].GetProperty("image").GetString());
        Assert.AreEqual(string.Empty, imported.Cards[0].Question);
        CollectionAssert.AreEqual(image, imported.Cards[0].ImageData);
    }

    [TestMethod]
    public void Serialize_AnswerImage_RoundTripsImageBytes()
    {
        var data = CreatePackageData(1);
        var image = CardImageTestData.Png;
        var card = data.Cards[0] with { AnswerImageData = image };

        var json = PackageExportSerializer.Serialize(data.Package, [card]);
        var imported = new PackageImportParser().Parse(json);
        using var document = JsonDocument.Parse(json);

        Assert.AreEqual(
            Convert.ToBase64String(image),
            document.RootElement.GetProperty("cards")[0].GetProperty("answerImage").GetString());
        CollectionAssert.AreEqual(image, imported.Cards[0].AnswerImageData);
    }

    [TestMethod]
    public void Serialize_UnsortedAndDuplicateCards_PreservesPositionOrderAndDuplicates()
    {
        var data = CreatePackageData(3);
        var duplicate = data.Cards[0] with { Id = data.Cards[2].Id, Position = 2 };

        var json = PackageExportSerializer.Serialize(data.Package, [duplicate, data.Cards[1], data.Cards[0]]);
        var imported = new PackageImportParser().Parse(json);

        CollectionAssert.AreEqual(new[] { "Question 0", "Question 1", "Question 0" },
            imported.Cards.Select(card => card.Question).ToArray());
        Assert.AreEqual(imported.Cards[0].Answer, imported.Cards[2].Answer);
        CollectionAssert.AreEqual(new[] { "first", "second" }, imported.Cards[2].Tags.ToArray());
    }

    [TestMethod]
    public void Serialize_EmptyPackage_RejectsNonImportableExport()
    {
        var data = CreatePackageData(0);

        Assert.ThrowsExactly<PackageImportException>(
            () => PackageExportSerializer.Serialize(data.Package, data.Cards));
    }

    [TestMethod]
    [DataRow(5000, true)]
    [DataRow(5001, false)]
    public void Serialize_CardCount_EnforcesImportLimit(int count, bool accepted)
    {
        var data = CreatePackageData(1);
        var cards = Enumerable.Range(0, count)
            .Select(position => data.Cards[0] with { Position = position })
            .ToArray();

        if (accepted)
        {
            var imported = new PackageImportParser().Parse(PackageExportSerializer.Serialize(data.Package, cards));
            Assert.HasCount(count, imported.Cards);
        }
        else
        {
            Assert.ThrowsExactly<PackageImportException>(
                () => PackageExportSerializer.Serialize(data.Package, cards));
        }
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(0)]
    [DataRow(1)]
    public void Serialize_FileSize_EnforcesExactImportByteLimit(int bytesFromLimit)
    {
        var data = CreatePackageData(1);
        var card = data.Cards[0] with { Answer = "A" };
        var baselineLength = PackageExportSerializer.Serialize(data.Package, [card]).Length;
        var targetLength = PackageImportParser.MaximumFileSizeBytes + bytesFromLimit;
        card = card with { Answer = new string('A', targetLength - baselineLength + 1) };

        if (bytesFromLimit <= 0)
        {
            var json = PackageExportSerializer.Serialize(data.Package, [card]);
            Assert.HasCount(targetLength, json);
            Assert.AreEqual(card.Answer, new PackageImportParser().Parse(json).Cards[0].Answer);
        }
        else
        {
            Assert.ThrowsExactly<PackageImportException>(
                () => PackageExportSerializer.Serialize(data.Package, [card]));
        }
    }

    [TestMethod]
    public void Serialize_CardFromAnotherPackage_RejectsMixedContent()
    {
        var data = CreatePackageData(1);
        var foreignCard = data.Cards[0] with { PackageId = Guid.NewGuid().ToString("D") };

        var exception = Assert.ThrowsExactly<ArgumentException>(
            () => PackageExportSerializer.Serialize(data.Package, [foreignCard]));

        Assert.AreEqual("cards", exception.ParamName);
    }

    [TestMethod]
    public void Serialize_NullArguments_ReportsInvalidParameter()
    {
        var data = CreatePackageData(1);

        var missingPackage = Assert.ThrowsExactly<ArgumentNullException>(
            () => PackageExportSerializer.Serialize(null!, data.Cards));
        var missingCards = Assert.ThrowsExactly<ArgumentNullException>(
            () => PackageExportSerializer.Serialize(data.Package, null!));

        Assert.AreEqual("package", missingPackage.ParamName);
        Assert.AreEqual("cards", missingCards.ParamName);
    }
}
