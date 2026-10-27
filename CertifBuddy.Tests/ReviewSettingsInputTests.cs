using CertifBuddy.Desktop;
using System.Globalization;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class ReviewSettingsInputTests
{
    [TestMethod]
    [DataRow("00:00", "1", 0, 0, 1L)]
    [DataRow("23:59", "9223372036854775807", 23, 59, long.MaxValue)]
    [DataRow("14:30", "5", 14, 30, 5L)]
    public void TryParseSlot_AcceptsTimeAndIndividualQuestionCount(
        string time, string questions, int hour, int minute, long count)
    {
        Assert.IsTrue(ReviewSettingsInput.TryParseSlot(time, questions, out var slot));
        Assert.IsNotNull(slot);
        Assert.AreEqual(new TimeOnly(hour, minute), slot.Time);
        Assert.AreEqual(count, slot.Questions);
    }

    [TestMethod]
    [DataRow("", "1")]
    [DataRow("24:00", "1")]
    [DataRow("12:60", "1")]
    [DataRow("9:00", "1")]
    [DataRow("09:00:01", "1")]
    [DataRow("09:00", "0")]
    [DataRow("09:00", "-1")]
    [DataRow("09:00", "1.5")]
    [DataRow("09:00", "9223372036854775808")]
    public void TryParseSlot_RejectsInvalidTimesAndCounts(string time, string questions)
    {
        Assert.IsFalse(ReviewSettingsInput.TryParseSlot(time, questions, out var slot));
        Assert.IsNull(slot);
    }

    [TestMethod]
    public void TryParse_AcceptsLargeQuestionCountsAndIntervalsWithoutBusinessMaximum()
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
            "121",
            out questionsPerSeries,
            out intervalMinutes));
        Assert.AreEqual(long.MaxValue, questionsPerSeries);
        Assert.AreEqual(121, intervalMinutes);

        Assert.IsTrue(ReviewSettingsInput.TryParse(
            "1",
            "35791394",
            out _,
            out intervalMinutes));
        Assert.AreEqual(35_791_394, intervalMinutes);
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
    [DataRow("1", "35791395")]
    [DataRow("1", "2147483648")]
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

    [TestMethod]
    [DataRow("1", 1)]
    [DataRow("5", 5)]
    [DataRow("120", 120)]
    public void TryParseSnoozeMinutes_AcceptsWholeMinutesInRange(string text, int expected)
    {
        Assert.IsTrue(ReviewSettingsInput.TryParseSnoozeMinutes(text, out var minutes));
        Assert.AreEqual(expected, minutes);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("0")]
    [DataRow("-1")]
    [DataRow("1.5")]
    [DataRow("121")]
    [DataRow("text")]
    public void TryParseSnoozeMinutes_RejectsInvalidValuesWithoutPartialResult(string text)
    {
        Assert.IsFalse(ReviewSettingsInput.TryParseSnoozeMinutes(text, out var minutes));
        Assert.AreEqual(0, minutes);
    }
}
