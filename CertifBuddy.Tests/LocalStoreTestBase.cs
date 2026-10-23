using System.Globalization;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;
using Microsoft.Data.Sqlite;

namespace CertifBuddy.Tests;

public abstract class LocalStoreTestBase
{
    protected string TestDirectory { get; private set; } = null!;
    protected string DatabaseFilePath { get; private set; } = null!;
    protected LocalDatabase Database { get; private set; } = null!;
    protected LocalStore Store { get; private set; } = null!;

    [TestInitialize]
    public void Initialize()
    {
        TestDirectory = Path.Combine(
            Path.GetTempPath(),
            "CertifBuddy.Tests",
            Guid.NewGuid().ToString("N"));
        DatabaseFilePath = Path.Combine(TestDirectory, "certif-buddy.db");
        Database = new LocalDatabase(DatabaseFilePath);
        Database.Initialize();
        Store = new LocalStore(Database);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(TestDirectory))
        {
            Directory.Delete(TestDirectory, recursive: true);
        }
    }

    protected (PackageRecord Package, IReadOnlyList<CardRecord> Cards) CreatePackageData(int cardCount)
    {
        var now = Utc(2026, 10, 19, 8);
        var package = new PackageRecord(Guid.NewGuid().ToString("D"), "Réseaux", now, now);
        var cards = Enumerable.Range(0, cardCount)
            .Select(position => CreateCard(package.Id, position))
            .ToArray();
        return (package, cards);
    }

    protected static CardRecord CreateCard(string packageId, int position)
    {
        var tags = position switch
        {
            0 => new[] { "first", "second" },
            1 => new[] { "last" },
            _ => Array.Empty<string>()
        };
        return new CardRecord(
            Guid.NewGuid().ToString("D"),
            packageId,
            position,
            $"Question {position}",
            $"Answer {position}",
            position == 0 ? "An explanation" : null,
            "fr",
            Utc(2026, 10, 19, 8),
            tags);
    }

    protected void ExecuteSql(string sql, params (string Name, object? Value)[] parameters)
    {
        using var connection = Database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameters(command, parameters);
        command.ExecuteNonQuery();
    }

    protected int QueryInt32(string sql, params (string Name, object? Value)[] parameters)
    {
        using var connection = Database.OpenConnection();
        return ExecuteScalarInt32(connection, sql, parameters);
    }

    protected List<string> QueryStrings(string sql)
    {
        return QueryStrings(sql, 0);
    }

    protected List<string> QueryStrings(string sql, int columnIndex)
    {
        using var connection = Database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var values = new List<string>();
        while (reader.Read())
        {
            values.Add(reader.GetString(columnIndex));
        }

        return values;
    }

    protected static int ExecuteScalarInt32(
        SqliteConnection connection,
        string sql,
        params (string Name, object? Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameters(command, parameters);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    protected static void AddParameters(
        SqliteCommand command,
        IEnumerable<(string Name, object? Value)> parameters)
    {
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }
    }

    protected static SqliteConnection OpenRawConnection(string databasePath)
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

    protected static DateTimeOffset Utc(
        int year,
        int month,
        int day,
        int hour,
        int minute = 0)
    {
        return new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero);
    }

    protected static string SqlDate(DateTimeOffset value)
    {
        return value.UtcDateTime.ToString(
            "yyyy-MM-dd'T'HH:mm:ss.fff'Z'",
            CultureInfo.InvariantCulture);
    }
}
