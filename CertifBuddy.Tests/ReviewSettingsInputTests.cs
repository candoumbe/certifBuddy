using CertifBuddy.Desktop;
using System.Globalization;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class ReviewSettingsInputTests
{
    [TestMethod]
    public void TryParse_AcceptsLargeQuestionCountsAndIntervalBoundaries()
    {
        Assert.IsTrue(ReviewSettingsInput.TryParse(
            "2147483648",
            "1",
            out var questionsPerSeries,
            out var intervalMinutes));
        Assert.AreEqual(2147483648L, questionsPerSeries);
        Assert.AreEqual(1, intervalMinutes);

        Assert.IsTrue(ReviewSettingsInput.TryParse(
            long.MaxValue.ToString(CultureInfo.InvariantCulture),
            "120",
            out questionsPerSeries,
            out intervalMinutes));
        Assert.AreEqual(long.MaxValue, questionsPerSeries);
        Assert.AreEqual(120, intervalMinutes);
    }

    [TestMethod]
    [DataRow("", "10")]
    [DataRow("0", "10")]
    [DataRow("-1", "10")]
    [DataRow("1.5", "10")]
    [DataRow("text", "10")]
    [DataRow("9223372036854775808", "10")]
    [DataRow("1", "")]
    [DataRow("1", "0")]
    [DataRow("1", "-1")]
    [DataRow("1", "1.5")]
    [DataRow("1", "text")]
    [DataRow("1", "121")]
    public void TryParse_RejectsInvalidSettingsWithoutReturningPartialValues(
        string questionsText,
        string intervalMinutesText)
    {
        Assert.IsFalse(ReviewSettingsInput.TryParse(
            questionsText,
            intervalMinutesText,
            out var questionsPerSeries,
            out var intervalMinutes));
        Assert.AreEqual(0L, questionsPerSeries);
        Assert.AreEqual(0, intervalMinutes);
    }
}
