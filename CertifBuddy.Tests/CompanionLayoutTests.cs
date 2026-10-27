using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class CompanionLayoutTests
{
    private static readonly ScreenRect WorkArea = new(0, 0, 1000, 800);
    private static readonly ScreenSize Companion = new(100, 100);

    [TestMethod]
    [DataRow(-50.0, -20.0, 0.0, 0.0)]
    [DataRow(950.0, 760.0, 900.0, 700.0)]
    [DataRow(400.0, 300.0, 400.0, 300.0)]
    public void ClampToWorkArea_KeepsCompanionInsideWorkArea(
        double x,
        double y,
        double expectedX,
        double expectedY)
    {
        var clamped = CompanionLayout.ClampToWorkArea(WorkArea, Companion, new ScreenPoint(x, y));

        Assert.AreEqual(new ScreenPoint(expectedX, expectedY), clamped);
    }

    [TestMethod]
    public void ClampToWorkArea_SupportsSecondaryMonitorWithNegativeOrigin()
    {
        var secondary = new ScreenRect(-1280, 0, 1280, 984);

        var clamped = CompanionLayout.ClampToWorkArea(secondary, Companion, new ScreenPoint(10, 990));

        Assert.AreEqual(new ScreenPoint(-100, 884), clamped);
    }

    [TestMethod]
    public void ClampToWorkArea_AlignsOnTopLeftWhenCompanionIsLargerThanWorkArea()
    {
        var tiny = new ScreenRect(10, 20, 50, 50);

        var clamped = CompanionLayout.ClampToWorkArea(tiny, Companion, new ScreenPoint(300, 300));

        Assert.AreEqual(new ScreenPoint(10, 20), clamped);
    }

    [TestMethod]
    public void NormalizeAndDenormalize_RoundTripWithinWorkArea()
    {
        var topLeft = new ScreenPoint(450, 350);

        var normalized = CompanionLayout.Normalize(WorkArea, Companion, topLeft);
        var restored = CompanionLayout.Denormalize(WorkArea, Companion, normalized);

        Assert.AreEqual(0.5, normalized.X, 1e-9);
        Assert.AreEqual(0.5, normalized.Y, 1e-9);
        Assert.AreEqual(topLeft, restored);
    }

    [TestMethod]
    public void Normalize_ClampsOutsidePositionsBetweenZeroAndOne()
    {
        var normalized = CompanionLayout.Normalize(WorkArea, Companion, new ScreenPoint(5000, -5000));

        Assert.AreEqual(new NormalizedPosition(1, 0), normalized);
    }

    [TestMethod]
    public void Denormalize_AdaptsPositionToAnotherWorkAreaSize()
    {
        var larger = new ScreenRect(1000, 0, 2100, 1300);

        var restored = CompanionLayout.Denormalize(larger, Companion, new NormalizedPosition(1, 0.5));

        Assert.AreEqual(new ScreenPoint(3000, 600), restored);
    }

    [TestMethod]
    public void Normalize_ReturnsZeroWhenThereIsNoFreeSpace()
    {
        var exact = new ScreenRect(0, 0, 100, 100);

        var normalized = CompanionLayout.Normalize(exact, Companion, new ScreenPoint(0, 0));

        Assert.AreEqual(new NormalizedPosition(0, 0), normalized);
    }

    [TestMethod]
    public void Normalize_RejectsNonFinitePositions()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => CompanionLayout.Normalize(WorkArea, Companion, new ScreenPoint(double.NaN, 0)));
    }

    [TestMethod]
    public void Denormalize_RejectsNonFinitePositions()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => CompanionLayout.Denormalize(WorkArea, Companion, new NormalizedPosition(0, double.PositiveInfinity)));
    }

    [TestMethod]
    public void PlaceBubble_PrefersRightSideWhenThereIsEnoughSpace()
    {
        var companion = new ScreenRect(100, 300, 100, 100);

        var placement = CompanionLayout.PlaceBubble(WorkArea, companion, new ScreenSize(300, 200), gap: 8);

        Assert.AreEqual(BubbleSide.Right, placement.Side);
        Assert.AreEqual(new ScreenRect(208, 250, 300, 200), placement.Bounds);
    }

    [TestMethod]
    public void PlaceBubble_SwitchesToLeftSideNearRightEdge()
    {
        var companion = new ScreenRect(880, 300, 100, 100);

        var placement = CompanionLayout.PlaceBubble(WorkArea, companion, new ScreenSize(300, 200), gap: 8);

        Assert.AreEqual(BubbleSide.Left, placement.Side);
        Assert.AreEqual(new ScreenRect(572, 250, 300, 200), placement.Bounds);
    }

    [TestMethod]
    public void PlaceBubble_StaysVerticallyInsideWorkAreaNearTopAndBottomEdges()
    {
        var nearTop = CompanionLayout.PlaceBubble(
            WorkArea,
            new ScreenRect(100, 0, 100, 100),
            new ScreenSize(300, 400),
            gap: 8);
        var nearBottom = CompanionLayout.PlaceBubble(
            WorkArea,
            new ScreenRect(100, 700, 100, 100),
            new ScreenSize(300, 400),
            gap: 8);

        Assert.AreEqual(0, nearTop.Bounds.Top);
        Assert.AreEqual(800, nearBottom.Bounds.Bottom);
    }

    [TestMethod]
    public void PlaceBubble_ChoosesSideWithMostSpaceAndStaysVisibleWhenNeitherSideFits()
    {
        var narrow = new ScreenRect(0, 0, 500, 800);
        var companion = new ScreenRect(150, 300, 100, 100);

        var placement = CompanionLayout.PlaceBubble(narrow, companion, new ScreenSize(400, 200), gap: 8);

        Assert.AreEqual(BubbleSide.Right, placement.Side);
        Assert.AreEqual(100, placement.Bounds.Left);
        Assert.AreEqual(500, placement.Bounds.Right);
    }

    [TestMethod]
    public void PlaceBubble_WorksOnSecondaryMonitorWithNegativeCoordinates()
    {
        var secondary = new ScreenRect(-1280, -200, 1280, 1024);
        var companion = new ScreenRect(-110, 400, 100, 100);

        var placement = CompanionLayout.PlaceBubble(secondary, companion, new ScreenSize(300, 200), gap: 8);

        Assert.AreEqual(BubbleSide.Left, placement.Side);
        Assert.IsGreaterThanOrEqualTo(secondary.Left, placement.Bounds.Left);
        Assert.IsLessThanOrEqualTo(secondary.Right, placement.Bounds.Right);
    }

    [TestMethod]
    public void PlaceNotification_AnchorsInBottomRightCornerNextToNotificationArea()
    {
        var workArea = new ScreenRect(0, 0, 1920, 1032);

        var topLeft = CompanionLayout.PlaceNotification(workArea, new ScreenSize(440, 112), margin: 12);

        Assert.AreEqual(new ScreenPoint(1468, 908), topLeft);
    }

    [TestMethod]
    public void PlaceNotification_StaysInsideWorkAreaWhenNotificationIsLarger()
    {
        var tiny = new ScreenRect(-1280, 40, 300, 100);

        var topLeft = CompanionLayout.PlaceNotification(tiny, new ScreenSize(440, 112), margin: 12);

        Assert.AreEqual(new ScreenPoint(-1280, 40), topLeft);
    }
}
