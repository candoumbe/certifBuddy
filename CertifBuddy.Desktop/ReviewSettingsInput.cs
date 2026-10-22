using System.Globalization;

namespace CertifBuddy.Desktop;

internal static class ReviewSettingsInput
{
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
            || parsedInterval is < 1 or > 120)
        {
            return false;
        }

        questionsPerSeries = parsedQuestions;
        intervalMinutes = parsedInterval;
        return true;
    }
}
