using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class CompanionPointerGestureTests
{
    [TestMethod]
    public void MovementBelowSystemThresholds_RemainsClick()
    {
        var gesture = new CompanionPointerGesture();
        gesture.Begin(new ScreenPoint(10, 10));

        Assert.IsFalse(gesture.TryStartDrag(
            new ScreenPoint(17.99, 14.99),
            horizontalThreshold: 8,
            verticalThreshold: 5));
        Assert.IsTrue(gesture.Complete());
    }

    [TestMethod]
    public void HorizontalSystemThreshold_StartsDrag()
    {
        var gesture = new CompanionPointerGesture();
        gesture.Begin(new ScreenPoint(10, 10));

        Assert.IsTrue(gesture.TryStartDrag(
            new ScreenPoint(18, 10),
            horizontalThreshold: 8,
            verticalThreshold: 5));
        Assert.IsFalse(gesture.Complete());
    }

    [TestMethod]
    public void VerticalSystemThreshold_StartsDrag()
    {
        var gesture = new CompanionPointerGesture();
        gesture.Begin(new ScreenPoint(10, 10));

        Assert.IsTrue(gesture.TryStartDrag(
            new ScreenPoint(10, 15),
            horizontalThreshold: 8,
            verticalThreshold: 5));
        Assert.IsFalse(gesture.Complete());
    }

    [TestMethod]
    public void CompletedClick_AllowsANewGesture()
    {
        var gesture = new CompanionPointerGesture();
        gesture.Begin(new ScreenPoint(10, 10));
        Assert.IsTrue(gesture.Complete());

        gesture.Begin(new ScreenPoint(20, 20));

        Assert.IsFalse(gesture.TryStartDrag(
            new ScreenPoint(20, 20),
            horizontalThreshold: 8,
            verticalThreshold: 5));
        Assert.IsTrue(gesture.Complete());
    }
}
