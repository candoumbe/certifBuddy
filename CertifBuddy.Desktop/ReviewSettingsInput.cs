using System.Globalization;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

internal static class ReviewSettingsInput
{
    public static bool TryParseSlot(string? timeText, string? questionsText, out DailyReviewSlot? slot)
    {
        slot = null;
        if (!TimeOnly.TryParseExact(timeText, "HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var time)
            || !long.TryParse(questionsText, NumberStyles.None,
                CultureInfo.InvariantCulture, out var questions)
            || questions < 1)
        {
            return false;
        }

        slot = new DailyReviewSlot(time, questions);
        return true;
    }

    public static bool TryParse(
        string? questionsText,
        string? intervalMinutesText,
        out long questionsPerSeries,
        out int intervalMinutes)
    {
        questionsPerSeries = 0;
        intervalMinutes = 0;

        if (!long.TryParse(
                questionsText,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var parsedQuestions)
            || parsedQuestions < 1
            || !int.TryParse(
                intervalMinutesText,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var parsedInterval)
            || parsedInterval is < AssistantSession.MinimumIntervalMinutes
                or > AssistantSession.MaximumIntervalMinutes)
        {
            return false;
        }

        questionsPerSeries = parsedQuestions;
        intervalMinutes = parsedInterval;
        return true;
    }

    public static bool TryParseSnoozeMinutes(string? minutesText, out int minutes)
    {
        minutes = 0;
        if (!int.TryParse(
                minutesText,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var parsedMinutes)
            || parsedMinutes is < 1 or > 120)
        {
            return false;
        }

        minutes = parsedMinutes;
        return true;
    }
}

internal sealed class DailyReviewSlotInput
{
    public string TimeText { get; set; } = "09:00";
    public string QuestionsText { get; set; } = "1";
}
