using System.Text.Json;
using CertifBuddy.Core;

namespace CertifBuddy.Infrastructure;

public sealed partial class LocalStore
{
    public AppSettings GetSettings()
    {
        return InConnection(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT active_package_id, interval_seconds, assistant_enabled,
                       ui_language, monitor_device_id, position_x, position_y,
                       questions_per_series, avatar_preset_id, companion_wandering_enabled,
                       use_fixed_schedule, daily_review_slots, pause_during_teams_meetings,
                       review_snooze_minutes
                FROM app_settings
                WHERE id = 1;
                """;
            using var reader = command.ExecuteReader();
            if (!reader.Read())
            {
                throw new LocalStorageException(
                    "La ligne de configuration locale est absente.",
                    new InvalidOperationException("La ligne app_settings id = 1 est absente."),
                    LocalStorageErrorKind.Corrupted);
            }

            var useFixedSchedule = reader.GetInt32(10) == 1;
            DailyReviewSlot[]? slots;
            try
            {
                slots = reader.IsDBNull(11)
                    ? null
                    : JsonSerializer.Deserialize<DailyReviewSlot[]>(reader.GetString(11))
                        ?? throw new JsonException("La liste des horaires est nulle.");
                DailyReviewSchedule.Validate(slots ?? [], useFixedSchedule);
            }
            catch (Exception exception) when (exception is JsonException or ArgumentException)
            {
                throw new LocalStorageException(
                    "Les horaires de révision enregistrés sont invalides.",
                    exception,
                    LocalStorageErrorKind.Corrupted);
            }

            return new AppSettings(
                reader.IsDBNull(0) ? null : reader.GetString(0),
                reader.GetInt32(1),
                reader.GetInt32(2) == 1,
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetDouble(5),
                reader.IsDBNull(6) ? null : reader.GetDouble(6),
                reader.GetInt64(7),
                reader.GetString(8),
                reader.GetInt32(9) == 1,
                useFixedSchedule,
                slots,
                reader.GetInt32(12) == 1,
                reader.GetInt32(13));
        });
    }

    public void SaveSettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        try
        {
            DailyReviewSchedule.Validate(settings.DailyReviewSlots ?? [], settings.UseFixedSchedule);
        }
        catch (ArgumentException exception)
        {
            throw new LocalStorageException("Les horaires de révision sont invalides.", exception);
        }

        if (settings.IntervalSeconds is < MinimumAssistantIntervalSeconds
            or > MaximumAssistantIntervalSeconds
            || settings.IntervalSeconds % 60 != 0)
        {
            throw new LocalStorageException(
                "L’intervalle de sollicitation doit être un nombre entier de minutes compris entre 1 et 120.",
                new ArgumentOutOfRangeException(nameof(settings), settings.IntervalSeconds, null));
        }

        if (settings.QuestionsPerSeries < MinimumQuestionsPerSeries)
        {
            throw new LocalStorageException(
                "Le nombre de questions par série doit être un entier positif.",
                new ArgumentOutOfRangeException(
                    nameof(settings),
                    settings.QuestionsPerSeries,
                    null));
        }

        if (settings.ReviewSnoozeMinutes is < 1 or > 120)
        {
            throw new LocalStorageException(
                "Le délai de rappel doit être un nombre entier de minutes compris entre 1 et 120.",
                new ArgumentOutOfRangeException(
                    nameof(settings),
                    settings.ReviewSnoozeMinutes,
                    null));
        }

        if (!AvatarStoryboard.PresetIds.Contains(settings.AvatarPresetId, StringComparer.Ordinal))
        {
            throw new LocalStorageException(
                $"Le preset avatar « {settings.AvatarPresetId} » n’est pas approuvé.",
                new ArgumentOutOfRangeException(nameof(settings), settings.AvatarPresetId, null));
        }

        InConnection(connection =>
        {
            if (settings.AssistantEnabled)
            {
                using var command = connection.CreateCommand();
                command.CommandText = """
                    SELECT EXISTS (
                        SELECT 1
                        FROM packages
                        INNER JOIN cards ON cards.package_id = packages.id
                        WHERE packages.id = $active_package_id
                    );
                    """;
                command.Parameters.AddWithValue(
                    "$active_package_id",
                    settings.ActivePackageId is null ? DBNull.Value : settings.ActivePackageId);
                if (Convert.ToInt32(command.ExecuteScalar()) != 1)
                {
                    throw new LocalStorageException(
                        "Sélectionnez un paquet contenant au moins une carte avant d’activer l’assistant.",
                        new InvalidOperationException("L’assistant nécessite un paquet actif non vide."));
                }
            }

            Execute(connection, null, """
                INSERT INTO app_settings (
                    id, active_package_id, interval_seconds, assistant_enabled,
                    ui_language, monitor_device_id, position_x, position_y,
                    questions_per_series, avatar_preset_id, companion_wandering_enabled,
                    use_fixed_schedule, daily_review_slots, pause_during_teams_meetings,
                    review_snooze_minutes
                ) VALUES (
                    1, $active_package_id, $interval_seconds, $assistant_enabled,
                    $ui_language, $monitor_device_id, $position_x, $position_y,
                    $questions_per_series, $avatar_preset_id, $companion_wandering_enabled,
                    $use_fixed_schedule, $daily_review_slots, $pause_during_teams_meetings,
                    $review_snooze_minutes
                )
                ON CONFLICT(id) DO UPDATE SET
                    active_package_id = excluded.active_package_id,
                    interval_seconds = excluded.interval_seconds,
                    assistant_enabled = excluded.assistant_enabled,
                    ui_language = excluded.ui_language,
                    monitor_device_id = excluded.monitor_device_id,
                    position_x = excluded.position_x,
                    position_y = excluded.position_y,
                    questions_per_series = excluded.questions_per_series,
                    avatar_preset_id = excluded.avatar_preset_id,
                    companion_wandering_enabled = excluded.companion_wandering_enabled,
                    use_fixed_schedule = excluded.use_fixed_schedule,
                    daily_review_slots = excluded.daily_review_slots,
                    pause_during_teams_meetings = excluded.pause_during_teams_meetings,
                    review_snooze_minutes = excluded.review_snooze_minutes;
                """,
                ("$active_package_id", settings.ActivePackageId),
                ("$interval_seconds", settings.IntervalSeconds),
                ("$assistant_enabled", settings.AssistantEnabled ? 1 : 0),
                ("$ui_language", settings.UiLanguage),
                ("$monitor_device_id", settings.MonitorDeviceId),
                ("$position_x", settings.PositionX),
                ("$position_y", settings.PositionY),
                ("$questions_per_series", settings.QuestionsPerSeries),
                ("$avatar_preset_id", settings.AvatarPresetId),
                ("$companion_wandering_enabled", settings.CompanionWanderingEnabled ? 1 : 0),
                ("$use_fixed_schedule", settings.UseFixedSchedule ? 1 : 0),
                ("$pause_during_teams_meetings", settings.PauseDuringTeamsMeetings ? 1 : 0),
                ("$review_snooze_minutes", settings.ReviewSnoozeMinutes),
                ("$daily_review_slots", settings.DailyReviewSlots is null
                    ? null : JsonSerializer.Serialize(settings.DailyReviewSlots)));
            return true;
        });
    }

    /// <summary>
    /// Persists the companion monitor and its position normalized to that monitor work area,
    /// without touching the other preferences.
    /// </summary>
    public void SaveCompanionPosition(string monitorDeviceId, NormalizedPosition position)
    {
        if (string.IsNullOrWhiteSpace(monitorDeviceId)
            || !double.IsFinite(position.X)
            || !double.IsFinite(position.Y)
            || position.X is < 0 or > 1
            || position.Y is < 0 or > 1)
        {
            throw new LocalStorageException(
                "La position du compagnon doit indiquer un moniteur et des coordonnées normalisées entre 0 et 1.",
                new ArgumentOutOfRangeException(nameof(position), position, null));
        }

        InConnection(connection =>
        {
            Execute(connection, null, """
                UPDATE app_settings
                SET monitor_device_id = $monitor_device_id,
                    position_x = $position_x,
                    position_y = $position_y
                WHERE id = 1;
                """,
                ("$monitor_device_id", monitorDeviceId),
                ("$position_x", position.X),
                ("$position_y", position.Y));
            return true;
        });
    }
}
