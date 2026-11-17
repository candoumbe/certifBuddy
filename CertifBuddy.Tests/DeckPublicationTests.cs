using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class DeckPublicationTests
{
    private string _root = null!;

    [TestInitialize]
    public void Initialize()
    {
        _root = Path.Combine(Path.GetTempPath(), "CertifBuddy publication", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_root, recursive: true);

    [TestMethod]
    public void Restore_FailedRestoreRetainsBackupAndReportsStableFailure()
    {
        var target = Path.Combine(_root, "deck.bdeck");
        var temporary = Path.Combine(_root, "deck.tmp");
        var backup = Path.Combine(_root, "deck.backup");
        File.WriteAllText(backup, "original");
        var pending = new OutputPublication.PendingFile(target, temporary) { Backup = backup };
        using (var locked = new FileStream(backup, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var failure = Assert.ThrowsExactly<AggregateException>(() =>
                OutputPublication.Restore([pending], [], new IOException("Publication failure")));
            var diagnostic = DeckDiagnostics.Get(failure)!;
            Assert.AreEqual("OUTPUT_RESTORE_FAILED", diagnostic.Code);
            StringAssert.Contains(diagnostic.Message, backup);
        }
        Assert.AreEqual("original", File.ReadAllText(backup));
    }

    [TestMethod]
    public void BackupCleanupFailure_ReportsWarningAndLeavesPublishedDataIntact()
    {
        var backup = Path.Combine(_root, "deck.backup");
        var published = Path.Combine(_root, "deck.bdeck");
        File.WriteAllText(backup, "original");
        File.WriteAllText(published, "published");
        var diagnostics = new List<DeckDiagnostic>();
        using (var locked = new FileStream(backup, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            OutputPublication.DeleteBackup(backup, diagnostics.Add);
        }
        Assert.HasCount(1, diagnostics);
        Assert.AreEqual("warning", diagnostics[0].Severity);
        Assert.AreEqual("OUTPUT_CLEANUP_WARNING", diagnostics[0].Code);
        Assert.AreEqual("published", File.ReadAllText(published));
        Assert.AreEqual("original", File.ReadAllText(backup));
    }

    [TestMethod]
    public void OutputLinks_AreRejectedBeforePublishingAnyFiles()
    {
        var directory = Path.Combine(_root, "destination");
        var junction = Path.Combine(_root, "link");
        Directory.CreateDirectory(directory);
        using (var process = Process.Start(new ProcessStartInfo
        {
            FileName = Environment.GetEnvironmentVariable("ComSpec")!,
            Arguments = $"/c mklink /J \"{junction}\" \"{directory}\"",
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        })!)
        {
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.AreEqual(0, process.ExitCode, error);
        }
        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            var code = DeckTool.Run(["text", "escape", "-o", Path.Combine(junction, "text.txt"), "--format", "json"],
                output, error, new StringReader("text"));
            Assert.AreEqual(3, code);
            Assert.AreEqual("", error.ToString());
            using var document = JsonDocument.Parse(output.ToString());
            Assert.AreEqual("OUTPUT_PATH_UNSAFE",
                document.RootElement.GetProperty("diagnostics")[0].GetProperty("code").GetString());
            Assert.HasCount(0, Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(junction);
        }
    }
}
