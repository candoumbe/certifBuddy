using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class LocalStorageErrorTextTests
{
    [TestMethod]
    public void GetKindKey_EveryKindHasDistinctBilingualExplanation()
    {
        var keys = Enum.GetValues<LocalStorageErrorKind>()
            .Select(LocalStorageErrorText.GetKindKey)
            .ToArray();

        Assert.HasCount(keys.Length, keys.Distinct());
        foreach (var key in keys)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(UiText.Get(key, "fr")));
            Assert.IsFalse(string.IsNullOrWhiteSpace(UiText.Get(key, "en")));
        }
    }

    [TestMethod]
    [DataRow(LocalStorageErrorKind.Inaccessible, "fr", "inaccessible")]
    [DataRow(LocalStorageErrorKind.WriteFailed, "fr", "Rien n’a été enregistré")]
    [DataRow(LocalStorageErrorKind.Corrupted, "fr", "ni remplacée par une base vide")]
    [DataRow(LocalStorageErrorKind.IncompatibleVersion, "fr", "version plus récente")]
    [DataRow(LocalStorageErrorKind.OperationFailed, "fr", "Aucune donnée n’a été modifiée")]
    [DataRow(LocalStorageErrorKind.Inaccessible, "en", "cannot be accessed")]
    [DataRow(LocalStorageErrorKind.WriteFailed, "en", "Nothing was saved")]
    [DataRow(LocalStorageErrorKind.Corrupted, "en", "nor replaced with an empty database")]
    [DataRow(LocalStorageErrorKind.IncompatibleVersion, "en", "newer version")]
    [DataRow(LocalStorageErrorKind.OperationFailed, "en", "No data was changed")]
    public void Format_CombinesOperationKindExplanationAndDiagnostic(
        LocalStorageErrorKind kind,
        string language,
        string expectedExplanation)
    {
        var exception = new LocalStorageException(
            "Outer message.",
            new InvalidOperationException("Inner diagnostic."),
            kind);

        var message = LocalStorageErrorText.Format("ReviewResultNotSaved", exception, language);

        StringAssert.StartsWith(message, UiText.Get("ReviewResultNotSaved", language));
        StringAssert.Contains(message, expectedExplanation);
        StringAssert.Contains(message, UiText.Format("StorageDiagnostic", language, "Inner diagnostic."));
    }

    [TestMethod]
    public void Format_NeverAnnouncesSuccess()
    {
        var successTexts = new[]
        {
            UiText.Get("ImportCompletedTitle", "fr"),
            UiText.Get("ImportCompletedTitle", "en"),
            UiText.Get("TemplateSavedTitle", "fr"),
            UiText.Get("TemplateSavedTitle", "en")
        };

        foreach (var kind in Enum.GetValues<LocalStorageErrorKind>())
        {
            foreach (var language in new[] { "fr", "en" })
            {
                var message = LocalStorageErrorText.Format(
                    "PackageSaveFailed",
                    new LocalStorageException("x", new InvalidOperationException("y"), kind),
                    language);
                foreach (var successText in successTexts)
                {
                    Assert.DoesNotContain(successText, message);
                }
            }
        }
    }

    [TestMethod]
    public void FormatStartupFailure_IncludesDatabaseLocationAndExplanation()
    {
        var exception = new LocalStorageException(
            "Initialization failed.",
            new InvalidOperationException("file is not a database"),
            LocalStorageErrorKind.Corrupted);
        const string databasePath = @"C:\Users\someone\AppData\Local\CertifBuddy\certif-buddy.db";

        var message = LocalStorageErrorText.FormatStartupFailure(exception, databasePath, "fr");

        StringAssert.StartsWith(message, UiText.Get("StartupFailure", "fr"));
        StringAssert.Contains(message, UiText.Get("StorageErrorCorrupted", "fr"));
        StringAssert.Contains(message, databasePath);
        StringAssert.Contains(message, "file is not a database");
    }

    [TestMethod]
    public void Classify_MapsStorageFailuresToUserFacingCategories()
    {
        Assert.AreEqual(
            LocalStorageErrorKind.Inaccessible,
            LocalStorageException.Classify(new UnauthorizedAccessException()));
        Assert.AreEqual(
            LocalStorageErrorKind.Inaccessible,
            LocalStorageException.Classify(new IOException()));
        Assert.AreEqual(
            LocalStorageErrorKind.Corrupted,
            LocalStorageException.Classify(new FormatException()));
        Assert.AreEqual(
            LocalStorageErrorKind.OperationFailed,
            LocalStorageException.Classify(new InvalidOperationException()));
    }

    [TestMethod]
    [DataRow(14, 14, LocalStorageErrorKind.Inaccessible)]
    [DataRow(5, 5, LocalStorageErrorKind.Inaccessible)]
    [DataRow(8, 8, LocalStorageErrorKind.WriteFailed)]
    [DataRow(13, 13, LocalStorageErrorKind.WriteFailed)]
    [DataRow(10, 778, LocalStorageErrorKind.WriteFailed)]
    [DataRow(10, 1034, LocalStorageErrorKind.WriteFailed)]
    [DataRow(10, 266, LocalStorageErrorKind.Inaccessible)]
    [DataRow(10, 3850, LocalStorageErrorKind.Inaccessible)]
    [DataRow(10, 10, LocalStorageErrorKind.OperationFailed)]
    [DataRow(11, 11, LocalStorageErrorKind.Corrupted)]
    [DataRow(26, 26, LocalStorageErrorKind.Corrupted)]
    [DataRow(19, 2067, LocalStorageErrorKind.OperationFailed)]
    public void Classify_SqliteErrorCodes_DistinguishReadAndWriteFailures(
        int errorCode,
        int extendedErrorCode,
        LocalStorageErrorKind expectedKind)
    {
        var exception = new Microsoft.Data.Sqlite.SqliteException("SQLite failure", errorCode, extendedErrorCode);

        Assert.AreEqual(expectedKind, LocalStorageException.Classify(exception));
    }
}
