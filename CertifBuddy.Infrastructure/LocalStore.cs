using System.Globalization;
using System.Text.Json;
using CertifBuddy.Core;
using Microsoft.Data.Sqlite;

namespace CertifBuddy.Infrastructure;

public sealed partial class LocalStore
{
    private const int MaximumCardsPerPackage = 5000;
    private const int MinimumAssistantIntervalSeconds =
        CertifBuddy.Core.AssistantSession.MinimumIntervalMinutes * 60;
    private const int MaximumAssistantIntervalSeconds =
        CertifBuddy.Core.AssistantSession.MaximumIntervalMinutes * 60;
    private const long MinimumQuestionsPerSeries = 1;
    private readonly LocalDatabase _database;

    public LocalStore(LocalDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    private T InConnection<T>(Func<SqliteConnection, T> operation)
    {
        try
        {
            using var connection = _database.OpenConnection();
            return operation(connection);
        }
        catch (LocalStorageException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is SqliteException
                or IOException
                or UnauthorizedAccessException
                or InvalidOperationException
                or FormatException
                or InvalidCastException
                or OverflowException)
        {
            throw new LocalStorageException(
                "Une opération sur la base locale a échoué.",
                exception);
        }
    }

    private static int Execute(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string sql,
        params (string Name, object? Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command.ExecuteNonQuery();
    }

    private static string? SerializeDeckContent(DeckCardV2? content) =>
        content is null ? null : JsonSerializer.Serialize(
            content with { Uid = DeckIdentifier.Normalize(content.Uid, "$.cards.uid") });

    private static DeckCardV2? DeserializeDeckContent(string? json)
    {
        if (json is null)
        {
            return null;
        }

        try
        {
            var content = JsonSerializer.Deserialize<DeckCardV2>(json)
                ?? throw new JsonException("Le contenu de la carte est nul.");
            return content with { Uid = DeckIdentifier.Normalize(content.Uid, "$.cards.uid") };
        }
        catch (Exception exception) when (exception is JsonException or InvalidDataException)
        {
            throw new LocalStorageException(
                "Le contenu d’une carte v2 dans la base locale est invalide.",
                exception,
                LocalStorageErrorKind.Corrupted);
        }
    }

    private static string FormatDate(DateTimeOffset value)
    {
        return value.UtcDateTime.ToString(
            "yyyy-MM-dd'T'HH:mm:ss.fff'Z'",
            CultureInfo.InvariantCulture);
    }

    private static DateTimeOffset ParseDate(string value)
    {
        return DateTimeOffset.Parse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
    }

    private static void ValidateUuidV4(string value, string parameterName)
    {
        if (!Guid.TryParseExact(value, "D", out var parsed))
        {
            throw new ArgumentException("L’identifiant doit être un GUID au format texte.", parameterName);
        }
    }

    private static void ValidateDeckIdentifier(string value, string parameterName)
    {
        if (!DeckIdentifier.IsValid(value))
        {
            throw new ArgumentException("L’identifiant doit respecter les règles d’identifiant ASCII.", parameterName);
        }
    }
}
