using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class DailyScheduleSessionTests
{
    private static readonly DateTimeOffset InitialTime = new(2026, 10, 20, 8, 0, 0, TimeSpan.Zero);
    private static readonly DailyReviewSlot[] Slots =
        [new(new TimeOnly(9, 0), 2), new(new TimeOnly(14, 0), 5)];

    [TestMethod]
    public void FixedSchedule_UsesEachSlotsQuestionCountAtTheExactTime()
    {
        var clock = new ScheduleClock(InitialTime);
        var session = CreateSession(clock);
        session.StartImmediately();
        Assert.IsFalse(session.CanPresent);
        Assert.AreEqual(InitialTime.AddHours(1), session.NextPresentationAt);
        clock.Advance(TimeSpan.FromHours(1) - TimeSpan.FromTicks(1));
        Assert.IsFalse(session.CanPresent);
        clock.Advance(TimeSpan.FromTicks(1));
        Assert.IsTrue(session.TryBeginPresentation(true));
        Assert.AreEqual(2L, session.SeriesTarget);
        session.CompletePresentation(true);
        Assert.IsTrue(session.TryBeginPresentation(true));
        session.CompletePresentation(true);
        Assert.IsFalse(session.IsSeriesActive);
        Assert.IsFalse(session.CanPresent);
        Assert.AreEqual(InitialTime.AddHours(6), session.NextPresentationAt);

        clock.Advance(TimeSpan.FromHours(5));
        Assert.IsTrue(session.TryBeginPresentation(true));
        Assert.AreEqual(5L, session.SeriesTarget);
    }

    [TestMethod]
    public void FixedSchedule_RestartAndResumeSkipMissedSlots()
    {
        var clock = new ScheduleClock(InitialTime.AddHours(2));
        var session = CreateSession(clock, initiallyActive: true);
        Assert.IsFalse(session.CanPresent);
        Assert.AreEqual(InitialTime.AddHours(6), session.NextPresentationAt);
        session.Suspend();
        clock.Advance(TimeSpan.FromHours(5));
        session.Resume();
        Assert.IsFalse(session.CanPresent);
        Assert.AreEqual(InitialTime.AddDays(1).AddHours(1), session.NextPresentationAt);

        session.Pause();
        clock.Advance(TimeSpan.FromDays(1));
        session.Start();
        Assert.IsFalse(session.CanPresent);
        Assert.AreEqual(InitialTime.AddDays(2).AddHours(1), session.NextPresentationAt);
    }

    [TestMethod]
    public void FixedSchedule_SkipsExpiredSlotAndDoesNotReplayIt()
    {
        var clock = new ScheduleClock(InitialTime);
        var session = CreateSession(clock);
        session.Start();
        clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromMinutes(1));

        Assert.IsFalse(session.CanPresent);
        Assert.AreEqual(InitialTime.AddHours(6), session.NextPresentationAt);
    }

    [TestMethod]
    public void FixedSchedule_ManualQuestionDoesNotShiftTheNextSlot()
    {
        var clock = new ScheduleClock(InitialTime);
        var session = CreateSession(clock);
        session.Start();
        Assert.IsTrue(session.TryBeginManualPresentation(true));
        clock.Advance(TimeSpan.FromMinutes(20));
        session.CompletePresentation();

        Assert.AreEqual(InitialTime.AddHours(1), session.NextPresentationAt);
        Assert.IsFalse(session.IsSeriesActive);
        Assert.IsFalse(session.CanPresent);
    }

    [TestMethod]
    public void FixedSchedule_ManualSeriesUsesAndConsumesTheNextSlot()
    {
        var clock = new ScheduleClock(InitialTime);
        var session = CreateSession(clock);
        session.Start();
        Assert.AreEqual(InitialTime.AddHours(1), session.NextPresentationAt);

        Assert.IsTrue(session.TryBeginManualSeriesPresentation(true));
        Assert.AreEqual(2L, session.SeriesTarget);
        Assert.AreEqual(InitialTime.AddHours(6), session.NextPresentationAt);
        session.CompletePresentation(hasMoreEligibleCards: true);
        Assert.IsTrue(session.TryBeginPresentation(true));
        session.CompletePresentation(hasMoreEligibleCards: true);

        Assert.IsFalse(session.IsSeriesActive);
        Assert.IsFalse(session.CanPresent);
        Assert.AreEqual(InitialTime.AddHours(6), session.NextPresentationAt);
    }

    [TestMethod]
    public void FixedSchedule_OverlappingSeriesAndEmptySlotsAreNotQueued()
    {
        var clock = new ScheduleClock(InitialTime);
        var session = CreateSession(clock);
        session.Start();
        clock.Advance(TimeSpan.FromHours(1));
        Assert.IsTrue(session.TryBeginPresentation(true));
        clock.Advance(TimeSpan.FromHours(5));
        session.CompletePresentation(true);
        Assert.IsTrue(session.TryBeginPresentation(true));
        Assert.AreEqual(2L, session.SeriesTarget);
        session.CompletePresentation(true);
        Assert.AreEqual(InitialTime.AddDays(1).AddHours(1), session.NextPresentationAt);

        clock.Advance(TimeSpan.FromHours(19));
        Assert.IsFalse(session.TryBeginPresentation(false));
        session.EndSeries();
        Assert.AreEqual(InitialTime.AddDays(1).AddHours(6), session.NextPresentationAt);
    }

    [TestMethod]
    public void SetSchedule_PreservesCurrentTargetAndCanReturnToIntervalMode()
    {
        var clock = new ScheduleClock(InitialTime);
        var session = CreateSession(clock);
        session.Start();
        clock.Advance(TimeSpan.FromHours(1));
        Assert.IsTrue(session.TryBeginPresentation(true));
        session.SetSchedule(true, [new(new TimeOnly(10, 0), 8)]);
        Assert.AreEqual(2L, session.SeriesTarget);
        session.CompletePresentation(false);
        Assert.AreEqual(InitialTime.AddHours(2), session.NextPresentationAt);

        session.SetQuestionsPerSeries(4);
        session.SetSchedule(false, Slots);
        Assert.AreEqual(clock.GetUtcNow().AddMinutes(10), session.NextPresentationAt);
        clock.Advance(TimeSpan.FromMinutes(10));
        Assert.IsTrue(session.TryBeginPresentation(true));
        Assert.AreEqual(4L, session.SeriesTarget);
    }

    private static AssistantSession CreateSession(ScheduleClock clock, bool initiallyActive = false) =>
        new(initiallyActive: initiallyActive, timeProvider: clock,
            useFixedSchedule: true, dailyReviewSlots: Slots);

    private sealed class ScheduleClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public void Advance(TimeSpan duration) => _now += duration;
    }
}
