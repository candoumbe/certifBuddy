using System.Text;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class PackageImportFileReaderTests
{
    private string _testDirectory = null!;
    private string _filePath = null!;
    private readonly PackageImportFileReader _reader = new();

    [TestInitialize]
    public void Initialize()
    {
        _testDirectory = Path.Combine(
            Path.GetTempPath(),
            "CertifBuddy.Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDirectory);
        _filePath = Path.Combine(_testDirectory, "package.bdeck");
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
    public void Read_ValidFile_ReturnsPackageWithoutChangingSource()
    {
        var sourceBytes = BdeckSerializer.Write(new DeckV2(Guid.NewGuid().ToString("D"), "Source", null,
            [new DeckCardV2(Guid.NewGuid().ToString("D"), null, "Q", "A", [], [])]));
        File.WriteAllBytes(_filePath, sourceBytes);
        var originalWriteTime = File.GetLastWriteTimeUtc(_filePath);

        var package = _reader.Read(_filePath);

        Assert.AreEqual("Source", package.Title);
        CollectionAssert.AreEqual(sourceBytes, File.ReadAllBytes(_filePath));
        Assert.AreEqual(originalWriteTime, File.GetLastWriteTimeUtc(_filePath));
        CollectionAssert.AreEqual(
            new[] { "package.bdeck" },
            Directory.GetFiles(_testDirectory).Select(Path.GetFileName).ToArray());
    }

    [TestMethod]
    public void Read_OversizedFile_RejectsEntireSource()
    {
        File.WriteAllBytes(
            _filePath,
            new byte[PackageImportParser.MaximumFileSizeBytes + 1]);

        var exception = Assert.ThrowsExactly<PackageImportException>(
            () => _reader.Read(_filePath));

        StringAssert.Contains(exception.Message, "50 Mio");
        Assert.AreEqual(PackageImportParser.MaximumFileSizeBytes + 1, new FileInfo(_filePath).Length);
    }

    [TestMethod]
    public void Read_MissingFile_ReportsReadError()
    {
        var missingPath = Path.Combine(_testDirectory, "missing.bdeck");

        var exception = Assert.ThrowsExactly<PackageImportException>(
            () => _reader.Read(missingPath));

        StringAssert.Contains(exception.Message, "n’a pas pu être lu");
    }

    [TestMethod]
    public void Read_EnglishMissingFile_ReportsLocalizedReadError()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(
            () => _reader.Read(Path.Combine(_testDirectory, "missing.bdeck"), "en"));

        Assert.AreEqual(
            $"File “{Path.Combine(_testDirectory, "missing.bdeck")}” could not be read.",
            exception.Message);
    }

    [TestMethod]
    public void Desktop_DoesNotDependOnTheAssemblyContainingTheLegacyReader()
    {
        var readerAssembly = typeof(PackageImportParser).Assembly;
        var productionAssemblies = new[]
        {
            typeof(DeckV2).Assembly, typeof(PackageImportFileReader).Assembly,
            typeof(CertifBuddy.Desktop.MainWindow).Assembly
        };
        foreach (var assembly in productionAssemblies)
        {
            Assert.AreNotEqual(readerAssembly, assembly);
            Assert.IsFalse(assembly.GetReferencedAssemblies().Any(reference => reference.Name == readerAssembly.GetName().Name));
        }
    }

    [TestMethod]
    [DataRow("legacy.json")]
    [DataRow("disguised.bdeck")]
    public void Read_RejectsLegacyJsonRegardlessOfFileExtension(string name)
    {
        var path = Path.Combine(_testDirectory, name);
        File.WriteAllText(path, PackageImportTemplate.CreateJson());

        Assert.ThrowsExactly<PackageImportException>(() => _reader.Read(path));
    }
}
