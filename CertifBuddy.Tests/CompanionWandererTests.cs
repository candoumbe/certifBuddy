using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class CompanionWandererTests
{
    private static readonly ScreenRect WorkArea = new(0, 0, 1000, 800);
    private static readonly ScreenSize Companion = new(100, 100);

    [TestMethod]
    public void Advance_MovesSlowlyTowardTargetOverTime()
    {
        var wanderer = new CompanionWanderer(new Random(7), speedPerSecond: 20);
        var start = new ScreenPoint(450, 350);

        var next = wanderer.Advance(start, WorkArea, Companion, TimeSpan.FromSeconds(1));

        var distance = Distance(start, next);
        Assert.IsGreaterThan(0, distance, "Le compagnon doit bouger lorsqu’il est actif.");
        Assert.IsLessThanOrEqualTo(20 + 1e-9, distance, "Déplacement trop rapide.");
    }

    [TestMethod]
    public void Advance_PositionVariesOverTimeAndStaysInsideWorkArea()
    {
        var wanderer = new CompanionWanderer(
            new Random(42),
            speedPerSecond: 200,
            minimumRest: TimeSpan.Zero,
            maximumRest: TimeSpan.FromSeconds(1));
        var position = new ScreenPoint(450, 350);
        var visited = new HashSet<ScreenPoint>();

        for (var tick = 0; tick < 2_000; tick++)
        {
            position = wanderer.Advance(position, WorkArea, Companion, TimeSpan.FromMilliseconds(100));
            visited.Add(position);
            Assert.IsTrue(position.X >= 0 && position.X <= 900, $"X hors zone : {position.X}.");
            Assert.IsTrue(position.Y >= 0 && position.Y <= 700, $"Y hors zone : {position.Y}.");
        }

        Assert.IsGreaterThan(100, visited.Count, "La position doit varier au cours du temps.");
    }

    [TestMethod]
    public void Advance_RestsAfterReachingTarget()
    {
        var wanderer = new CompanionWanderer(
            new Random(3),
            speedPerSecond: 100_000,
            minimumRest: TimeSpan.FromSeconds(5),
            maximumRest: TimeSpan.FromSeconds(5));
        var start = new ScreenPoint(450, 350);

        var reached = wanderer.Advance(start, WorkArea, Companion, TimeSpan.FromSeconds(1));
        var resting = wanderer.Advance(reached, WorkArea, Companion, TimeSpan.FromSeconds(1));

        Assert.AreNotEqual(start, reached);
        Assert.AreEqual(reached, resting);
    }

    [TestMethod]
    public void Advance_DoesNotMoveWithoutElapsedTime()
    {
        var wanderer = new CompanionWanderer(new Random(1));
        var start = new ScreenPoint(450, 350);

        Assert.AreEqual(start, wanderer.Advance(start, WorkArea, Companion, TimeSpan.Zero));
    }

    [TestMethod]
    public void Advance_CapsLongTimerGapsToAvoidJumps()
    {
        var wanderer = new CompanionWanderer(new Random(9), speedPerSecond: 20);
        var start = new ScreenPoint(450, 350);

        var next = wanderer.Advance(start, WorkArea, Companion, TimeSpan.FromMinutes(10));

        Assert.IsLessThanOrEqualTo(20 + 1e-9, Distance(start, next));
    }

    [TestMethod]
    public void Advance_BringsBackPositionWhenWorkAreaShrinks()
    {
        var wanderer = new CompanionWanderer(new Random(5));
        var smaller = new ScreenRect(0, 0, 500, 400);

        var next = wanderer.Advance(new ScreenPoint(850, 650), smaller, Companion, TimeSpan.FromMilliseconds(40));

        Assert.IsTrue(next.X <= 400 && next.Y <= 300);
    }

    [TestMethod]
    public void Reset_ForgetsPreviousTarget()
    {
        var wanderer = new CompanionWanderer(new Random(11));
        wanderer.Advance(new ScreenPoint(450, 350), WorkArea, Companion, TimeSpan.FromMilliseconds(40));
        Assert.IsNotNull(wanderer.Target);

        wanderer.Reset();

        Assert.IsNull(wanderer.Target);
    }

    [TestMethod]
    public void Reset_ClearsRestSoWanderingCanResumeImmediately()
    {
        var wanderer = new CompanionWanderer(
            new Random(3),
            speedPerSecond: 100_000,
            minimumRest: TimeSpan.FromSeconds(5),
            maximumRest: TimeSpan.FromSeconds(5));
        var start = new ScreenPoint(450, 350);
        var reached = wanderer.Advance(start, WorkArea, Companion, TimeSpan.FromSeconds(1));

        Assert.AreEqual(reached, wanderer.Advance(reached, WorkArea, Companion, TimeSpan.FromSeconds(1)));

        wanderer.Reset();

        var resumed = wanderer.Advance(reached, WorkArea, Companion, TimeSpan.FromMilliseconds(40));
        Assert.IsGreaterThan(0, Distance(reached, resumed));
    }

    [TestMethod]
    public void Constructor_RejectsInvalidSettings()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => new CompanionWanderer(new Random(1), speedPerSecond: 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => new CompanionWanderer(
                new Random(1),
                minimumRest: TimeSpan.FromSeconds(5),
                maximumRest: TimeSpan.FromSeconds(1)));
    }

    [TestMethod]
    [DataRow(true, false, false, true, true)]
    [DataRow(false, false, false, true, false)]
    [DataRow(true, true, false, true, false)]
    [DataRow(true, false, true, true, false)]
    [DataRow(true, false, false, false, false)]
    public void MotionPolicy_StopsWanderingWhenPausedQuestionDisplayedOrDragged(
        bool isAssistantActive,
        bool isQuestionDisplayed,
        bool isBeingDragged,
        bool isWanderingEnabled,
        bool expected)
    {
        Assert.AreEqual(
            expected,
            CompanionMotionPolicy.CanWander(
                isAssistantActive,
                isQuestionDisplayed,
                isBeingDragged,
                isWanderingEnabled));
    }

    [TestMethod]
    public void MotionPolicy_StopsWanderingWhenSessionIsSuspendedOrClosed()
    {
        var session = new AssistantSession(initiallyActive: true);
        Assert.IsTrue(CompanionMotionPolicy.CanWander(session.IsActive, false, false));

        session.Suspend();
        Assert.IsFalse(CompanionMotionPolicy.CanWander(session.IsActive, false, false));

        session.Resume();
        session.Close();
        Assert.IsFalse(CompanionMotionPolicy.CanWander(session.IsActive, false, false));
    }

    private static double Distance(ScreenPoint from, ScreenPoint to) =>
        Math.Sqrt(Math.Pow(to.X - from.X, 2) + Math.Pow(to.Y - from.Y, 2));
}
