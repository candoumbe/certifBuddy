namespace CertifBuddy.Core;

public static class ReviewScheduler
{
    private static readonly TimeSpan AgainDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan HardDelay = TimeSpan.FromMinutes(8);

    public static CardReviewState CalculateNextState(
        CardReviewState currentState,
        ReviewOutcome outcome,
        DateTimeOffset finalizedAt)
    {
        ArgumentNullException.ThrowIfNull(currentState);
        if (currentState.Level is < 0 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(currentState));
        }

        if (!Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome));
        }

        if (outcome is ReviewOutcome.Passed or ReviewOutcome.NoResult)
        {
            return currentState;
        }

        var level = outcome switch
        {
            ReviewOutcome.Again => 0,
            ReviewOutcome.Hard => currentState.Level,
            ReviewOutcome.Good => Math.Min(currentState.Level + 1, 5),
            ReviewOutcome.Easy => Math.Min(currentState.Level + 2, 5),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome))
        };

        return currentState with
        {
            Level = level,
            DueAt = finalizedAt + GetNextReviewDelay(currentState.Level, outcome),
            LastReviewedAt = finalizedAt
        };
    }

    public static TimeSpan GetNextReviewDelay(int currentLevel, ReviewOutcome outcome)
    {
        if (currentLevel is < 0 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(currentLevel));
        }

        if (!Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome));
        }

        var nextLevel = outcome switch
        {
            ReviewOutcome.Again => 0,
            ReviewOutcome.Hard => currentLevel,
            ReviewOutcome.Good => Math.Min(currentLevel + 1, 5),
            ReviewOutcome.Easy => Math.Min(currentLevel + 2, 5),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome))
        };

        return outcome switch
        {
            ReviewOutcome.Again => AgainDelay,
            ReviewOutcome.Hard => HardDelay,
            _ => IntervalForLevel(nextLevel)
        };
    }

    public static CardReviewState? SelectNextCard(
        IEnumerable<CardReviewState> reviewStates,
        DateTimeOffset now,
        string? lastCardId = null,
        IReadOnlySet<string>? excludedCardIds = null)
    {
        ArgumentNullException.ThrowIfNull(reviewStates);

        var eligible = reviewStates
            .Where(state =>
                (state.LastReviewedAt is null || state.DueAt <= now)
                && (excludedCardIds is null || !excludedCardIds.Contains(state.CardId)))
            .OrderBy(state => state.DueAt)
            .ThenBy(state => state.CardId, StringComparer.Ordinal);
        CardReviewState? firstEligible = null;
        foreach (var state in eligible)
        {
            firstEligible ??= state;
            if (!string.Equals(state.CardId, lastCardId, StringComparison.Ordinal))
            {
                return state;
            }
        }

        return firstEligible;
    }

    private static TimeSpan IntervalForLevel(int level)
    {
        return level switch
        {
            1 => TimeSpan.FromHours(1),
            2 => TimeSpan.FromHours(4),
            3 => TimeSpan.FromHours(24),
            4 => TimeSpan.FromHours(72),
            5 => TimeSpan.FromHours(168),
            _ => throw new ArgumentOutOfRangeException(nameof(level))
        };
    }
}
