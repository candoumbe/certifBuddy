using CertifBuddy.Core;

namespace CertifBuddy.Infrastructure;

public sealed partial class LocalStore
{
    public PackageCardReviewDistribution GetPackageCardReviewDistribution(
        string? packageId,
        DateTimeOffset now)
    {
        if (packageId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        }

        return InConnection(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT
                    COALESCE(SUM(CASE WHEN state.last_reviewed_at IS NULL THEN 1 ELSE 0 END), 0),
                    COALESCE(SUM(CASE
                        WHEN state.last_reviewed_at IS NOT NULL AND state.due_at <= $now
                        THEN 1 ELSE 0 END), 0),
                    COALESCE(SUM(CASE
                        WHEN state.last_reviewed_at IS NOT NULL AND state.due_at > $now
                        THEN 1 ELSE 0 END), 0)
                FROM cards
                INNER JOIN card_review_state AS state ON state.card_id = cards.id
                WHERE ($package_id IS NULL OR cards.package_id = $package_id);
                """;
            command.Parameters.AddWithValue(
                "$package_id",
                packageId is null ? DBNull.Value : packageId);
            command.Parameters.AddWithValue("$now", FormatDate(now));

            using var reader = command.ExecuteReader();
            if (!reader.Read())
            {
                throw new InvalidOperationException(
                    "La répartition des cartes n’a pas pu être calculée.");
            }

            return new PackageCardReviewDistribution(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetInt32(2));
        });
    }

    public ReviewTimelineStatistics GetReviewTimelineStatistics(
        string? packageId,
        DateOnly startDate,
        DateOnly endDate,
        TimeZoneInfo localTimeZone)
    {
        if (packageId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        }

        ArgumentNullException.ThrowIfNull(localTimeZone);
        return ReviewTimelineAggregator.Aggregate(
            GetReviewEvents(packageId),
            startDate,
            endDate,
            localTimeZone);
    }

    public ReviewStatistics GetReviewStatistics(string? packageId, DateTimeOffset now)
    {
        if (packageId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        }

        return InConnection(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                WITH selected_cards AS (
                    SELECT cards.id, state.level, state.due_at, state.last_reviewed_at
                    FROM cards
                    INNER JOIN card_review_state AS state ON state.card_id = cards.id
                    WHERE ($package_id IS NULL OR cards.package_id = $package_id)
                ),
                selected_events AS (
                    SELECT events.outcome
                    FROM review_events AS events
                    INNER JOIN selected_cards ON selected_cards.id = events.card_id
                )
                SELECT
                    (SELECT COUNT(*) FROM selected_events),
                    (SELECT COUNT(*) FROM selected_events WHERE outcome = 'again'),
                    (SELECT COUNT(*) FROM selected_events WHERE outcome = 'hard'),
                    (SELECT COUNT(*) FROM selected_events WHERE outcome = 'good'),
                    (SELECT COUNT(*) FROM selected_events WHERE outcome = 'easy'),
                    (SELECT COUNT(*) FROM selected_events WHERE outcome = 'passed'),
                    (SELECT COUNT(*) FROM selected_events WHERE outcome = 'no_result'),
                    (SELECT COUNT(*)
                     FROM selected_cards
                     WHERE last_reviewed_at IS NULL OR due_at <= $now),
                    (SELECT MIN(due_at) FROM selected_cards WHERE due_at > $now),
                    (SELECT SUM(level) FROM selected_cards),
                    (SELECT COUNT(*) FROM selected_cards);
                """;
            command.Parameters.AddWithValue(
                "$package_id",
                packageId is null ? DBNull.Value : packageId);
            command.Parameters.AddWithValue("$now", FormatDate(now));

            using var reader = command.ExecuteReader();
            if (!reader.Read())
            {
                throw new InvalidOperationException(
                    "Les statistiques locales n’ont pas pu être calculées.");
            }

            var levelSum = reader.IsDBNull(9) ? (long?)null : reader.GetInt64(9);
            var cardCount = reader.GetInt64(10);
            decimal? averageReviewLevel = levelSum is null
                ? null
                : (decimal)levelSum.Value / cardCount;

            return new ReviewStatistics(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetInt32(2),
                reader.GetInt32(3),
                reader.GetInt32(4),
                reader.GetInt32(5),
                reader.GetInt32(6),
                reader.GetInt32(7),
                reader.IsDBNull(8) ? null : ParseDate(reader.GetString(8)),
                averageReviewLevel);
        });
    }
}
