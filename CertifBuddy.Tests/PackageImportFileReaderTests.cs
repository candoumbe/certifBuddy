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
        _filePath = Path.Combine(_testDirectory, "package.json");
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
        var sourceBytes = Encoding.UTF8.GetBytes("""
            {"format":"certif-buddy","schemaVersion":1,"title":"Source",
             "cards":[{"question":"Q","answer":"A"}]}
            """);
        File.WriteAllBytes(_filePath, sourceBytes);
        var originalWriteTime = File.GetLastWriteTimeUtc(_filePath);

        var package = _reader.Read(_filePath);

        Assert.AreEqual("Source", package.Title);
        CollectionAssert.AreEqual(sourceBytes, File.ReadAllBytes(_filePath));
        Assert.AreEqual(originalWriteTime, File.GetLastWriteTimeUtc(_filePath));
        CollectionAssert.AreEqual(
            new[] { "package.json" },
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

        StringAssert.Contains(exception.Message, "10 Mio");
        Assert.AreEqual(PackageImportParser.MaximumFileSizeBytes + 1, new FileInfo(_filePath).Length);
    }

    [TestMethod]
    public void Read_MissingFile_ReportsReadError()
    {
        var missingPath = Path.Combine(_testDirectory, "missing.json");

        var exception = Assert.ThrowsExactly<PackageImportException>(
            () => _reader.Read(missingPath));

        StringAssert.Contains(exception.Message, "n’a pas pu être lu");
    }

    [TestMethod]
    public void Read_EnglishMissingFile_ReportsLocalizedReadError()
    {
        var exception = Assert.ThrowsExactly<PackageImportException>(
            () => _reader.Read(Path.Combine(_testDirectory, "missing.json"), "en"));

        Assert.AreEqual(
            $"File “{Path.Combine(_testDirectory, "missing.json")}” could not be read.",
            exception.Message);
    }
}
