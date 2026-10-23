using System.Globalization;
using System.Text;
using CertifBuddy.Core;
using Microsoft.Data.Sqlite;

namespace CertifBuddy.Infrastructure;

public sealed class LocalStore
{
    private const int MaximumCardsPerPackage = 5000;
    private const int MinimumAssistantIntervalSeconds = 60;
    private const int MaximumAssistantIntervalSeconds = 7200;
    private const long MinimumQuestionsPerSeries = 1;
    private readonly LocalDatabase _database;

    public LocalStore(LocalDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public void CreatePackage(
        PackageRecord package,
        IReadOnlyCollection<CardRecord> cards,
        DateTimeOffset importedAt)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(cards);
        ValidateUuidV4(package.Id, nameof(package));
        if (cards.Count is < 1 or > MaximumCardsPerPackage)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cards),
                $"Un paquet doit contenir entre 1 et {MaximumCardsPerPackage} cartes.");
        }

        foreach (var card in cards)
        {
            ArgumentNullException.ThrowIfNull(card);
            ValidateUuidV4(card.Id, nameof(cards));
            if (!string.Equals(card.PackageId, package.Id, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Toutes les cartes doivent appartenir au paquet créé.",
                    nameof(cards));
            }

            ArgumentNullException.ThrowIfNull(card.Tags);
        }

        InConnection((connection) =>
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                Execute(connection, transaction, """
                    INSERT INTO packages (id, name, created_at, updated_at)
                    VALUES ($id, $name, $created_at, $updated_at);
                    """,
                    ("$id", package.Id),
                    ("$name", package.Name),
                    ("$created_at", FormatDate(package.CreatedAt)),
                    ("$updated_at", FormatDate(package.UpdatedAt)));

                foreach (var card in cards)
                {
                    Execute(connection, transaction, """
                        INSERT INTO cards (
                            id, package_id, position, question, answer,
                            explanation, language, created_at
                        ) VALUES (
                            $id, $package_id, $position, $question, $answer,
                            $explanation, $language, $created_at
                        );
                        """,
                        ("$id", card.Id),
                        ("$package_id", card.PackageId),
                        ("$position", card.Position),
                        ("$question", card.Question),
                        ("$answer", card.Answer),
                        ("$explanation", card.Explanation),
                        ("$language", card.Language),
                        ("$created_at", FormatDate(card.CreatedAt)));

                    Execute(connection, transaction, """
                        INSERT INTO card_review_state (card_id, level, due_at, last_reviewed_at)
                        VALUES ($card_id, 0, $due_at, NULL);
                        """,
                        ("$card_id", card.Id),
                        ("$due_at", FormatDate(importedAt)));

                    for (var position = 0; position < card.Tags.Count; position++)
                    {
                        Execute(connection, transaction, """
                            INSERT INTO card_tags (card_id, tag, position)
                            VALUES ($card_id, $tag, $position);
                            """,
                            ("$card_id", card.Id),
                            ("$tag", card.Tags[position]),
                            ("$position", position));
                    }
                }

                transaction.Commit();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }

            return true;
        });
    }

    public IReadOnlyList<PackageRecord> GetPackages()
    {
        return InConnection(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT id, name, created_at, updated_at
                FROM packages
                ORDER BY created_at, id;
                """;
            using var reader = command.ExecuteReader();
            var packages = new List<PackageRecord>();
            while (reader.Read())
            {
                packages.Add(new PackageRecord(
                    reader.GetString(0),
                    reader.GetString(1),
                    ParseDate(reader.GetString(2)),
                    ParseDate(reader.GetString(3))));
            }

            return (IReadOnlyList<PackageRecord>)packages;
        });
    }

    public IReadOnlyList<PackageSummary> GetPackageSummaries()
    {
        return InConnection(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT packages.id, packages.name, packages.created_at, packages.updated_at,
                       COUNT(cards.id)
                FROM packages
                LEFT JOIN cards ON cards.package_id = packages.id
                GROUP BY packages.id, packages.name, packages.created_at, packages.updated_at
                ORDER BY packages.created_at, packages.id;
                """;
            using var reader = command.ExecuteReader();
            var summaries = new List<PackageSummary>();
            while (reader.Read())
            {
                summaries.Add(new PackageSummary(
                    new PackageRecord(
                        reader.GetString(0),
                        reader.GetString(1),
                        ParseDate(reader.GetString(2)),
                        ParseDate(reader.GetString(3))),
                    reader.GetInt32(4)));
            }

            return (IReadOnlyList<PackageSummary>)summaries;
        });
    }

    public PackageRecord? GetPackage(string packageId)
    {
        return InConnection(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT id, name, created_at, updated_at
                FROM packages
                WHERE id = $id;
                """;
            command.Parameters.AddWithValue("$id", packageId);
            using var reader = command.ExecuteReader();
            return reader.Read()
                ? new PackageRecord(
                    reader.GetString(0),
                    reader.GetString(1),
                    ParseDate(reader.GetString(2)),
                    ParseDate(reader.GetString(3)))
                : null;
        });
    }

    public bool RenamePackage(string packageId, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        ArgumentNullException.ThrowIfNull(name);
        var normalizedName = name.Trim();
        var characterCount = normalizedName.EnumerateRunes().Count();
        if (characterCount is < 1 or > 100)
        {
            throw new ArgumentException(
                "Le nom du paquet doit contenir entre 1 et 100 caractères après suppression des espaces superflus.",
                nameof(name));
        }

        return InConnection(connection =>
            Execute(
                connection,
                null,
                """
                UPDATE packages
                SET name = $name, updated_at = $updated_at
                WHERE id = $id;
                """,
                ("$name", normalizedName),
                ("$updated_at", FormatDate(DateTimeOffset.UtcNow)),
                ("$id", packageId)) > 0);
    }

    public IReadOnlyList<CardRecord> GetCards(string packageId)
    {
        return InConnection(connection =>
        {
            var cards = new List<CardRecord>();
            using (var command = connection.CreateCommand())
            {
                command.CommandText = """
                    SELECT id, package_id, position, question, answer, explanation, language, created_at
                    FROM cards
                    WHERE package_id = $package_id
                    ORDER BY position;
                    """;
                command.Parameters.AddWithValue("$package_id", packageId);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    cards.Add(new CardRecord(
                        reader.GetString(0),
                        reader.GetString(1),
                        reader.GetInt32(2),
                        reader.GetString(3),
                        reader.GetString(4),
                        reader.IsDBNull(5) ? null : reader.GetString(5),
                        reader.IsDBNull(6) ? null : reader.GetString(6),
                        ParseDate(reader.GetString(7)),
                        Array.Empty<string>()));
                }
            }

            if (cards.Count == 0)
            {
                return (IReadOnlyList<CardRecord>)cards;
            }

            var tagsByCard = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            using (var command = connection.CreateCommand())
            {
                command.CommandText = """
                    SELECT tags.card_id, tags.tag
                    FROM card_tags AS tags
                    INNER JOIN cards ON cards.id = tags.card_id
                    WHERE cards.package_id = $package_id
                    ORDER BY cards.position, tags.position;
                    """;
                command.Parameters.AddWithValue("$package_id", packageId);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var cardId = reader.GetString(0);
                    if (!tagsByCard.TryGetValue(cardId, out var tags))
                    {
                        tags = [];
                        tagsByCard.Add(cardId, tags);
                    }

                    tags.Add(reader.GetString(1));
                }
            }

            return cards
                .Select(card => card with
                {
                    Tags = tagsByCard.TryGetValue(card.Id, out var tags)
                        ? tags
                        : Array.Empty<string>()
                })
                .ToArray();
        });
    }

    public CardRecord CreateCard(
        string packageId,
        CardContent content,
        DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        ValidateUuidV4(packageId, nameof(packageId));
        var normalizedContent = CardContentValidator.ValidateAndNormalize(content);
        var cardId = Guid.NewGuid().ToString("D");

        return InConnection(connection =>
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                using var positionCommand = connection.CreateCommand();
                positionCommand.Transaction = transaction;
                positionCommand.CommandText = """
                    SELECT COALESCE(MAX(position), -1) + 1
                    FROM cards
                    WHERE package_id = $package_id;
                    """;
                positionCommand.Parameters.AddWithValue("$package_id", packageId);
                var position = Convert.ToInt32(positionCommand.ExecuteScalar());
                if (position >= PackageImportParser.MaximumCards)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(packageId),
                        $"Un paquet ne peut pas contenir plus de {PackageImportParser.MaximumCards} cartes.");
                }

                Execute(connection, transaction, """
                    INSERT INTO cards (
                        id, package_id, position, question, answer,
                        explanation, language, created_at
                    ) VALUES (
                        $id, $package_id, $position, $question, $answer,
                        $explanation, $language, $created_at
                    );
                    """,
                    ("$id", cardId),
                    ("$package_id", packageId),
                    ("$position", position),
                    ("$question", normalizedContent.Question),
                    ("$answer", normalizedContent.Answer),
                    ("$explanation", normalizedContent.Explanation),
                    ("$language", normalizedContent.Language),
                    ("$created_at", FormatDate(createdAt)));

                Execute(connection, transaction, """
                    INSERT INTO card_review_state (card_id, level, due_at, last_reviewed_at)
                    VALUES ($card_id, 0, $due_at, NULL);
                    """,
                    ("$card_id", cardId),
                    ("$due_at", FormatDate(createdAt)));
                InsertCardTags(connection, transaction, cardId, normalizedContent.Tags);
                transaction.Commit();

                return new CardRecord(
                    cardId,
                    packageId,
                    position,
                    normalizedContent.Question,
                    normalizedContent.Answer,
                    normalizedContent.Explanation,
                    normalizedContent.Language,
                    createdAt,
                    normalizedContent.Tags);
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    public bool UpdateCard(string cardId, CardContent content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cardId);
        var normalizedContent = CardContentValidator.ValidateAndNormalize(content);

        return InConnection(connection =>
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                var updated = Execute(connection, transaction, """
                    UPDATE cards
                    SET question = $question,
                        answer = $answer,
                        explanation = $explanation,
                        language = $language
                    WHERE id = $id;
                    """,
                    ("$question", normalizedContent.Question),
                    ("$answer", normalizedContent.Answer),
                    ("$explanation", normalizedContent.Explanation),
                    ("$language", normalizedContent.Language),
                    ("$id", cardId));
                if (updated == 0)
                {
                    transaction.Commit();
                    return false;
                }

                Execute(
                    connection,
                    transaction,
                    "DELETE FROM card_tags WHERE card_id = $card_id;",
                    ("$card_id", cardId));
                InsertCardTags(connection, transaction, cardId, normalizedContent.Tags);
                transaction.Commit();
                return true;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    public bool DeleteCard(string packageId, string cardId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        ArgumentException.ThrowIfNullOrWhiteSpace(cardId);
        return InConnection(connection =>
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                var deleted = Execute(
                    connection,
                    transaction,
                    "DELETE FROM cards WHERE id = $card_id AND package_id = $package_id;",
                    ("$card_id", cardId),
                    ("$package_id", packageId)) > 0;
                transaction.Commit();
                return deleted;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    public bool DeletePackage(string packageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        return InConnection(connection =>
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                Execute(
                    connection,
                    transaction,
                    """
                    UPDATE app_settings
                    SET assistant_enabled = 0
                    WHERE active_package_id = $id;
                    """,
                    ("$id", packageId));
                var deleted = Execute(
                    connection,
                    transaction,
                    "DELETE FROM packages WHERE id = $id;",
                    ("$id", packageId)) > 0;
                transaction.Commit();
                return deleted;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    public CardReviewState? GetReviewState(string cardId)
    {
        return InConnection(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT card_id, level, due_at, last_reviewed_at
                FROM card_review_state
                WHERE card_id = $card_id;
                """;
            command.Parameters.AddWithValue("$card_id", cardId);
            using var reader = command.ExecuteReader();
            return reader.Read()
                ? ReadReviewState(reader)
                : null;
        });
    }

    public string? GetNextReviewCardId(
        string packageId,
        DateTimeOffset now,
        string? lastCardId = null,
        IReadOnlySet<string>? excludedCardIds = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        return InConnection(connection =>
        {
            var reviewStates = new List<CardReviewState>();
            using (var command = connection.CreateCommand())
            {
                command.CommandText = """
                    SELECT state.card_id, state.level, state.due_at, state.last_reviewed_at
                    FROM card_review_state AS state
                    INNER JOIN cards ON cards.id = state.card_id
                    WHERE cards.package_id = $package_id;
                    """;
                command.Parameters.AddWithValue("$package_id", packageId);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    reviewStates.Add(ReadReviewState(reader));
                }
            }

            return ReviewScheduler.SelectNextCard(
                reviewStates,
                now,
                lastCardId,
                excludedCardIds)?.CardId;
        });
    }

    public ReviewEvent StartReview(string cardId, DateTimeOffset shownAt)
    {
        ValidateUuidV4(cardId, nameof(cardId));
        var eventId = Guid.NewGuid().ToString("D");
        return InConnection(connection =>
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                CardReviewState state;
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = """
                        SELECT card_id, level, due_at, last_reviewed_at
                        FROM card_review_state
                        WHERE card_id = $card_id;
                        """;
                    command.Parameters.AddWithValue("$card_id", cardId);
                    using var reader = command.ExecuteReader();
                    if (!reader.Read())
                    {
                        throw new InvalidOperationException(
                            $"La carte « {cardId} » n’a pas d’état de révision.");
                    }

                    state = ReadReviewState(reader);
                }

                Execute(connection, transaction, """
                    INSERT INTO review_events (
                        id, card_id, shown_at, answered_at, outcome,
                        level_before, level_after, due_at_before, due_at_after
                    ) VALUES (
                        $id, $card_id, $shown_at, NULL, NULL,
                        $level_before, NULL, $due_at_before, NULL
                    );
                    """,
                    ("$id", eventId),
                    ("$card_id", cardId),
                    ("$shown_at", FormatDate(shownAt)),
                    ("$level_before", state.Level),
                    ("$due_at_before", FormatDate(state.DueAt)));

                transaction.Commit();
                return new ReviewEvent(
                    eventId,
                    cardId,
                    shownAt,
                    null,
                    null,
                    state.Level,
                    null,
                    state.DueAt,
                    null);
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    public ReviewEvent CompleteReview(
        string eventId,
        DateTimeOffset answeredAt,
        ReviewOutcome outcome)
    {
        ValidateUuidV4(eventId, nameof(eventId));
        if (!Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome));
        }

        return InConnection(connection =>
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                ReviewEvent reviewEvent;
                CardReviewState currentState;
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = """
                        SELECT events.id, events.card_id, events.shown_at, events.answered_at,
                               events.outcome, events.level_before, events.level_after,
                               events.due_at_before, events.due_at_after,
                               state.card_id, state.level, state.due_at, state.last_reviewed_at
                        FROM review_events AS events
                        INNER JOIN card_review_state AS state ON state.card_id = events.card_id
                        WHERE events.id = $id;
                        """;
                    command.Parameters.AddWithValue("$id", eventId);
                    using var reader = command.ExecuteReader();
                    if (!reader.Read())
                    {
                        throw new InvalidOperationException(
                            $"La sollicitation « {eventId} » est introuvable.");
                    }

                    reviewEvent = ReadReviewEvent(reader);
                    currentState = ReadReviewState(reader, 9);
                }

                if (reviewEvent.Outcome is not null || reviewEvent.AnsweredAt is not null)
                {
                    throw new InvalidOperationException(
                        $"La sollicitation « {eventId} » a déjà été finalisée.");
                }

                var nextState = ReviewScheduler.CalculateNextState(currentState, outcome, answeredAt);
                var changesReviewState = nextState != currentState;
                var levelAfter = nextState.Level;
                var dueAtAfter = nextState.DueAt;

                if (changesReviewState)
                {
                    var updated = Execute(connection, transaction, """
                        UPDATE card_review_state
                        SET level = $level, due_at = $due_at, last_reviewed_at = $reviewed_at
                        WHERE card_id = $card_id;
                        """,
                        ("$level", nextState.Level),
                        ("$due_at", FormatDate(nextState.DueAt)),
                        ("$reviewed_at", FormatDate(answeredAt)),
                        ("$card_id", reviewEvent.CardId));
                    if (updated != 1)
                    {
                        throw new InvalidOperationException(
                            $"L’état de révision de la carte « {reviewEvent.CardId} » n’existe plus.");
                    }
                }

                var finalized = Execute(connection, transaction, """
                    UPDATE review_events
                    SET answered_at = $answered_at, outcome = $outcome,
                        level_after = $level_after, due_at_after = $due_at_after
                    WHERE id = $id AND outcome IS NULL AND answered_at IS NULL;
                    """,
                    ("$answered_at", FormatDate(answeredAt)),
                    ("$outcome", ToDatabaseOutcome(outcome)),
                    ("$level_after", levelAfter),
                    ("$due_at_after", FormatDate(dueAtAfter)),
                    ("$id", eventId));
                if (finalized != 1)
                {
                    throw new InvalidOperationException(
                        $"La sollicitation « {eventId} » ne peut pas être finalisée deux fois.");
                }

                transaction.Commit();
                return reviewEvent with
                {
                    AnsweredAt = answeredAt,
                    Outcome = outcome,
                    LevelAfter = levelAfter,
                    DueAtAfter = dueAtAfter
                };
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    public int RecoverOpenReviews(DateTimeOffset recoveredAt)
    {
        return InConnection(connection =>
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                var recovered = Execute(connection, transaction, """
                    UPDATE review_events
                    SET answered_at = $recovered_at,
                        outcome = 'no_result',
                        level_after = level_before,
                        due_at_after = due_at_before
                    WHERE outcome IS NULL AND answered_at IS NULL;
                    """,
                    ("$recovered_at", FormatDate(recoveredAt)));
                transaction.Commit();
                return recovered;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }

    public IReadOnlyList<ReviewEvent> GetReviewEvents(string? packageId)
    {
        if (packageId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        }

        return InConnection(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT events.id, events.card_id, events.shown_at, events.answered_at,
                       events.outcome, events.level_before, events.level_after,
                       events.due_at_before, events.due_at_after
                FROM review_events AS events
                INNER JOIN cards ON cards.id = events.card_id
                WHERE ($package_id IS NULL OR cards.package_id = $package_id)
                ORDER BY events.shown_at, events.id;
                """;
            command.Parameters.AddWithValue(
                "$package_id",
                packageId is null ? DBNull.Value : packageId);
            using var reader = command.ExecuteReader();
            var events = new List<ReviewEvent>();
            while (reader.Read())
            {
                events.Add(ReadReviewEvent(reader));
            }

            return (IReadOnlyList<ReviewEvent>)events;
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

    public AppSettings GetSettings()
    {
        return InConnection(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT active_package_id, interval_seconds, assistant_enabled,
                       ui_language, monitor_device_id, position_x, position_y,
                       questions_per_series, avatar_preset_id, companion_wandering_enabled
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
                reader.GetInt32(9) == 1);
        });
    }

    public void SaveSettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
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
                    questions_per_series, avatar_preset_id, companion_wandering_enabled
                ) VALUES (
                    1, $active_package_id, $interval_seconds, $assistant_enabled,
                    $ui_language, $monitor_device_id, $position_x, $position_y,
                    $questions_per_series, $avatar_preset_id, $companion_wandering_enabled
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
                    companion_wandering_enabled = excluded.companion_wandering_enabled;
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
                ("$companion_wandering_enabled", settings.CompanionWanderingEnabled ? 1 : 0));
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

    private static void InsertCardTags(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string cardId,
        IReadOnlyList<string> tags)
    {
        for (var position = 0; position < tags.Count; position++)
        {
            Execute(
                connection,
                transaction,
                """
                INSERT INTO card_tags (card_id, tag, position)
                VALUES ($card_id, $tag, $position);
                """,
                ("$card_id", cardId),
                ("$tag", tags[position]),
                ("$position", position));
        }
    }

    private static CardReviewState ReadReviewState(
        SqliteDataReader reader,
        int startIndex = 0)
    {
        return new CardReviewState(
            reader.GetString(startIndex),
            reader.GetInt32(startIndex + 1),
            ParseDate(reader.GetString(startIndex + 2)),
            reader.IsDBNull(startIndex + 3)
                ? null
                : ParseDate(reader.GetString(startIndex + 3)));
    }

    private static ReviewEvent ReadReviewEvent(SqliteDataReader reader)
    {
        return new ReviewEvent(
            reader.GetString(0),
            reader.GetString(1),
            ParseDate(reader.GetString(2)),
            reader.IsDBNull(3) ? null : ParseDate(reader.GetString(3)),
            reader.IsDBNull(4) ? null : ParseOutcome(reader.GetString(4)),
            reader.GetInt32(5),
            reader.IsDBNull(6) ? null : reader.GetInt32(6),
            ParseDate(reader.GetString(7)),
            reader.IsDBNull(8) ? null : ParseDate(reader.GetString(8)));
    }

    private static string ToDatabaseOutcome(ReviewOutcome outcome)
    {
        return outcome switch
        {
            ReviewOutcome.Again => "again",
            ReviewOutcome.Hard => "hard",
            ReviewOutcome.Good => "good",
            ReviewOutcome.Easy => "easy",
            ReviewOutcome.Passed => "passed",
            ReviewOutcome.NoResult => "no_result",
            _ => throw new ArgumentOutOfRangeException(nameof(outcome))
        };
    }

    private static ReviewOutcome ParseOutcome(string outcome)
    {
        return outcome switch
        {
            "again" => ReviewOutcome.Again,
            "hard" => ReviewOutcome.Hard,
            "good" => ReviewOutcome.Good,
            "easy" => ReviewOutcome.Easy,
            "passed" => ReviewOutcome.Passed,
            "no_result" => ReviewOutcome.NoResult,
            _ => throw new FormatException(
                $"L’issue de révision « {outcome} » n’est pas reconnue.")
        };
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
            throw new ArgumentException("L’identifiant doit être un UUID v4 au format texte.", parameterName);
        }

        var canonical = parsed.ToString("D");
        if (canonical[14] != '4' || canonical[19] is not ('8' or '9' or 'a' or 'b'))
        {
            throw new ArgumentException("L’identifiant doit être un UUID v4 au format texte.", parameterName);
        }
    }
}
