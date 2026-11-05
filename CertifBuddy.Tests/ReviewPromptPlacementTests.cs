using System.Windows;
using System.Windows.Controls;
using CertifBuddy.Core;
using CertifBuddy.Desktop;
using Path = System.Windows.Shapes.Path;

namespace CertifBuddy.Tests;

public sealed partial class PackageQuestionsWindowTests
{
    private void VerifyReviewPromptTail_TracksCompanionAtScreenEdgesAndAfterResizing(CardRecord card)
    {
        var prompt = new ReviewPromptWindow(card, Store);
        var workArea = new ScreenRect(-1280, -200, 1280, 1000);
        try
        {
            prompt.Show();
            foreach (var percent in new[] { 100, 50, 200 })
            {
                prompt.SetSizePercent(percent);
                foreach (var x in new[] { -1100d, -128d })
                {
                    foreach (var y in new[] { -200d, 672d, 236d })
                    {
                        var companion = new ScreenRect(x, y, 128, 128);
                        prompt.PlaceNextTo(companion, workArea);
                        prompt.UpdateLayout();
                        AssertTailAlignment();

                        Control<Button>(prompt, "RevealAnswerButton")
                            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        prompt.UpdateLayout();
                        AssertTailAlignment();

                        void AssertTailAlignment()
                        {
                            var left = x == -1100;
                            Assert.AreEqual(left ? BubbleSide.Right : BubbleSide.Left, prompt.Side);
                            var tail = Control<Path>(prompt, left ? "TailLeft" : "TailRight");
                            var otherTail = Control<Path>(prompt, left ? "TailRight" : "TailLeft");
                            Assert.AreEqual(Visibility.Visible, tail.Visibility);
                            Assert.AreEqual(Visibility.Collapsed, otherTail.Visibility);
                            var center = tail.TransformToAncestor(prompt)
                                .Transform(new Point(tail.ActualWidth / 2, tail.ActualHeight / 2));
                            Assert.AreEqual(companion.Top + companion.Height / 2,
                                prompt.Top + center.Y, 1,
                                $"Tail alignment at size {percent}, companion ({x}, {y}).");
                            Assert.IsGreaterThanOrEqualTo(workArea.Top, prompt.Top);
                            Assert.IsLessThanOrEqualTo(workArea.Bottom + 0.01,
                                prompt.Top + prompt.ActualHeight);
                        }
                    }
                }
            }
        }
        finally
        {
            prompt.CloseIfOpen();
        }
    }
}
