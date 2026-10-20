using CertifBuddy.Core;
using CertifBuddy.Infrastructure;
using Microsoft.Data.Sqlite;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class LocalStorageErrorHandlingTests
{
    private const string SecretQuestion = "SECRET-QUESTION-7f3a";
    private const string SecretAnswer = "SECRET-ANSWER-7f3a";
    private const string SecretExplanation = "SECRET-EXPLANATION-7f3a";
    private const string SecretTag = "secret-tag-7f3a";

    private string _testDirectory = null!;
    private string _databaseFilePath = null!;

    [TestInitialize]
    public void Initialize()
    {
        _testDirectory = Path.Combine(
            Path.GetTempPath(),
            "CertifBuddy.Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDirectory);
        _databaseFilePath = Path.Combine(_testDirectory, "certif-buddy.db");
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (!Directory.Exists(_testDirectory))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(_testDirectory, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_testDirectory, recursive: true);
    }

    [TestMethod]
    public void Initialize_FileThatIsNotADatabase_IsReportedAsCorruptedAndLeftUntouched()
    {
        var originalContent = "not a SQLite database, but maybe the user's only copy"u8.ToArray();
        File.WriteAllBytes(_databaseFilePath, originalContent);

        var exception = Assert.ThrowsExactly<LocalStorageException>(
            () => new LocalDatabase(_databaseFilePath).Initialize());

        Assert.AreEqual(LocalStorageErrorKind.Corrupted, exception.Kind);
        CollectionAssert.AreEqual(originalContent, File.ReadAllBytes(_databaseFilePath));
    }

    [TestMethod]
    public void Initialize_DamagedDatabasePage_IsReportedAsCorruptedAndLeftUntouched()
    {
        CreateDatabaseWithPackage(cardCount: 400);
        int pageSize;
        using (var connection = OpenRawConnection(_databaseFilePath))
        {
            pageSize = ExecuteScalarInt32(connection, "PRAGMA page_size;");
        }

        var content = File.ReadAllBytes(_databaseFilePath);
        Assert.IsGreaterThan(pageSize * 8, content.Length);
        Array.Fill(content, (byte)0xFF, pageSize * 4, pageSize * 2);
        File.WriteAllBytes(_databaseFilePath, content);

        var exception = Assert.ThrowsExactly<LocalStorageException>(
            () => new LocalDatabase(_databaseFilePath).Initialize());

        Assert.AreEqual(LocalStorageErrorKind.Corrupted, exception.Kind);
        CollectionAssert.AreEqual(content, File.ReadAllBytes(_databaseFilePath));
    }

    [TestMethod]
    public void Initialize_CurrentVersionWithoutSchema_IsReportedAsCorruptedWithoutCreatingAnEmptySchema()
    {
        using (var connection = OpenRawConnection(_databaseFilePath))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = $"""
                CREATE TABLE unrelated (value TEXT);
                PRAGMA user_version = {LocalDatabase.CurrentSchemaVersion};
                """;
            command.ExecuteNonQuery();
        }

        var exception = Assert.ThrowsExactly<LocalStorageException>(
            () => new LocalDatabase(_databaseFilePath).Initialize());

        Assert.AreEqual(LocalStorageErrorKind.Corrupted, exception.Kind);
        StringAssert.Contains(exception.InnerException!.Message, "packages");
        using var verifiedConnection = OpenRawConnection(_databaseFilePath);
        Assert.AreEqual(0, ExecuteScalarInt32(verifiedConnection,
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'packages';"));
    }

    [TestMethod]
    public void MissingSettingsRow_IsReportedAsCorruptedAndNotRecreatedWithDefaults()
    {
        var (database, store, _) = CreateDatabaseWithPackage(cardCount: 1);
        using (var connection = database.OpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                DROP TRIGGER prevent_app_settings_deletion;
                DELETE FROM app_settings;
                """;
            command.ExecuteNonQuery();
        }

        var runtimeException = Assert.ThrowsExactly<LocalStorageException>(store.GetSettings);
        var startupException = Assert.ThrowsExactly<LocalStorageException>(
            () => new LocalDatabase(_databaseFilePath).Initialize());

        Assert.AreEqual(LocalStorageErrorKind.Corrupted, runtimeException.Kind);
        Assert.AreEqual(LocalStorageErrorKind.Corrupted, startupException.Kind);
        using var verifiedConnection = OpenRawConnection(_databaseFilePath);
        Assert.AreEqual(0, ExecuteScalarInt32(verifiedConnection, "SELECT COUNT(*) FROM app_settings;"));
        Assert.AreEqual(1, ExecuteScalarInt32(verifiedConnection, "SELECT COUNT(*) FROM packages;"));
    }

    [TestMethod]
    public void UnreadableStoredValue_IsReportedAsCorruptedStorageError()
    {
        var (database, store, package) = CreateDatabaseWithPackage(cardCount: 1);
        using (var connection = database.OpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE packages SET created_at = 'not-a-date';";
            command.ExecuteNonQuery();
        }

        var exception = Assert.ThrowsExactly<LocalStorageException>(store.GetPackages);

        Assert.AreEqual(LocalStorageErrorKind.Corrupted, exception.Kind);
        Assert.HasCount(1, store.GetCards(package.Id));
    }

    [TestMethod]
    public void Initialize_NewerSchemaVersion_IsReportedAsIncompatibleVersion()
    {
        using (var connection = OpenRawConnection(_databaseFilePath))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA user_version = 99;";
            command.ExecuteNonQuery();
        }

        var exception = Assert.ThrowsExactly<LocalStorageException>(
            () => new LocalDatabase(_databaseFilePath).Initialize());

        Assert.AreEqual(LocalStorageErrorKind.IncompatibleVersion, exception.Kind);
    }

    [TestMethod]
    public void Initialize_DatabaseLockedByAnotherProgram_IsReportedAsInaccessibleAndLeftUntouched()
    {
        CreateDatabaseWithPackage(cardCount: 1);
        var originalContent = File.ReadAllBytes(_databaseFilePath);

        LocalStorageException exception;
        using (new FileStream(_databaseFilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            exception = Assert.ThrowsExactly<LocalStorageException>(
                () => new LocalDatabase(_databaseFilePath).Initialize());
        }

        Assert.AreEqual(LocalStorageErrorKind.Inaccessible, exception.Kind);
        CollectionAssert.AreEqual(originalContent, File.ReadAllBytes(_databaseFilePath));
    }

    [TestMethod]
    public void Initialize_DataDirectoryBlockedByAFile_IsReportedAsInaccessible()
    {
        var blockerPath = Path.Combine(_testDirectory, "blocked");
        File.WriteAllText(blockerPath, "occupied");

        var exception = Assert.ThrowsExactly<LocalStorageException>(
            () => new LocalDatabase(Path.Combine(blockerPath, "certif-buddy.db")).Initialize());

        Assert.AreEqual(LocalStorageErrorKind.Inaccessible, exception.Kind);
    }

    [TestMethod]
    public void Writes_OnReadOnlyDatabase_AreReportedAsWriteFailuresAndPersistNothing()
    {
        var (_, store, package) = CreateDatabaseWithPackage(cardCount: 1);
        var settingsBefore = store.GetSettings();
        var reviewStateBefore = store.GetReviewState(store.GetCards(package.Id).Single().Id);
        File.SetAttributes(_databaseFilePath, FileAttributes.ReadOnly);
        var (secondPackage, secondCards) = CreatePackageData(cardCount: 1);
        var cardId = store.GetCards(package.Id).Single().Id;

        var failures = new[]
        {
            Assert.ThrowsExactly<LocalStorageException>(
                () => store.CreatePackage(secondPackage, secondCards, DateTimeOffset.UtcNow)),
            Assert.ThrowsExactly<LocalStorageException>(
                () => store.SaveSettings(settingsBefore with { UiLanguage = "en" })),
            Assert.ThrowsExactly<LocalStorageException>(
                () => store.RenamePackage(package.Id, "Renamed")),
            Assert.ThrowsExactly<LocalStorageException>(
                () => store.DeletePackage(package.Id)),
            Assert.ThrowsExactly<LocalStorageException>(
                () => store.StartReview(cardId, DateTimeOffset.UtcNow))
        };

        foreach (var failure in failures)
        {
            Assert.AreEqual(LocalStorageErrorKind.WriteFailed, failure.Kind);
        }

        File.SetAttributes(_databaseFilePath, FileAttributes.Normal);
        Assert.AreEqual(settingsBefore, store.GetSettings());
        Assert.AreEqual(package.Name, store.GetPackages().Single().Name);
        Assert.AreEqual(reviewStateBefore, store.GetReviewState(cardId));
        Assert.IsEmpty(store.GetReviewEvents(package.Id));
    }

    [TestMethod]
    public void Operations_AfterDatabaseFileDisappears_FailWithoutRecreatingAnEmptyDatabase()
    {
        var (_, store, _) = CreateDatabaseWithPackage(cardCount: 1);
        File.Delete(_databaseFilePath);

        var readException = Assert.ThrowsExactly<LocalStorageException>(store.GetPackageSummaries);
        var writeException = Assert.ThrowsExactly<LocalStorageException>(
            () => store.SaveSettings(AppSettings.Default));

        Assert.AreEqual(LocalStorageErrorKind.Inaccessible, readException.Kind);
        Assert.AreEqual(LocalStorageErrorKind.Inaccessible, writeException.Kind);
        Assert.IsFalse(File.Exists(_databaseFilePath));
    }

    [TestMethod]
    public void StorageErrors_DoNotExposeCardContentInMessagesOrUserText()
    {
        var (_, store, package) = CreateDatabaseWithPackage(cardCount: 1);
        var cards = store.GetCards(package.Id);

        var exception = Assert.ThrowsExactly<LocalStorageException>(
            () => store.CreatePackage(package, cards, DateTimeOffset.UtcNow));

        var texts = new List<string>
        {
            LocalStorageErrorText.Format("PackageSaveFailed", exception, "fr"),
            LocalStorageErrorText.Format("PackageSaveFailed", exception, "en"),
            exception.ToString()
        };
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            texts.Add(current.Message);
        }

        foreach (var text in texts)
        {
            foreach (var secret in new[] { SecretQuestion, SecretAnswer, SecretExplanation, SecretTag })
            {
                Assert.DoesNotContain(secret, text);
            }
        }

        Assert.HasCount(1, store.GetPackages());
    }

    private (LocalDatabase Database, LocalStore Store, PackageRecord Package) CreateDatabaseWithPackage(
        int cardCount)
    {
        var database = new LocalDatabase(_databaseFilePath);
        database.Initialize();
        var store = new LocalStore(database);
        var (package, cards) = CreatePackageData(cardCount);
        store.CreatePackage(package, cards, DateTimeOffset.UtcNow);
        return (database, store, package);
    }

    private static (PackageRecord Package, IReadOnlyList<CardRecord> Cards) CreatePackageData(int cardCount)
    {
        var now = DateTimeOffset.UtcNow;
        var package = new PackageRecord(Guid.NewGuid().ToString("D"), "Confidential", now, now);
        var cards = Enumerable.Range(0, cardCount)
            .Select(position => new CardRecord(
                Guid.NewGuid().ToString("D"),
                package.Id,
                position,
                $"{SecretQuestion} {position} {new string('q', 300)}",
                $"{SecretAnswer} {position}",
                SecretExplanation,
                "fr",
                now,
                [SecretTag]))
            .ToArray();
        return (package, cards);
    }

    private static SqliteConnection OpenRawConnection(string databasePath)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString());
        connection.Open();
        return connection;
    }

    private static int ExecuteScalarInt32(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt32(command.ExecuteScalar());
    }
}
