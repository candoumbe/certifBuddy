using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CertifBuddy.Core;
using CertifBuddy.Desktop;
using Path = System.Windows.Shapes.Path;

namespace CertifBuddy.Tests;

public sealed partial class PackageQuestionsWindowTests
{
    [STATestMethod]
    public void ReviewPrompt_ActionButtonBordersAreNotClipped()
    {
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        UiResources.SetLanguage("fr");
        try
        {
            foreach (var longQuestion in new[] { false, true })
            {
                var prompt = ReviewPromptWindow.CreatePreview(Store);
                try
                {
                    if (longQuestion)
                    {
                        Control<TextBlock>(prompt, "QuestionTextBlock").Text =
                            string.Join("\n", Enumerable.Repeat("Long question content", 100));
                    }

                    prompt.Show();
                    foreach (var revealed in new[] { false, true })
                    {
                        if (revealed)
                        {
                            Control<Button>(prompt, "RevealAnswerButton")
                                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        }

                        foreach (var percent in new[] { 100, 50, 75, 110, 125, 150, 200 })
                        {
                            prompt.SetSizePercent(percent);
                            prompt.UpdateLayout();
                            foreach (var name in new[] { "AnotherQuestionButton", "RevealAnswerButton",
                                         "EditCardButton", "AgainButton", "HardButton", "GoodButton", "EasyButton" })
                            {
                                var button = Control<Button>(prompt, name);
                                if (!button.IsVisible)
                                {
                                    continue;
                                }

                                var chrome = (Border)button.Template.FindName("Chrome", button);
                                var bounds = new Rect(chrome.RenderSize);
                                for (Visual visual = chrome; visual != prompt;)
                                {
                                    var parent = (Visual)VisualTreeHelper.GetParent(visual);
                                    bounds = visual.TransformToAncestor(parent).TransformBounds(bounds);
                                    var clip = VisualTreeHelper.GetClip(parent);
                                    if (clip is not null)
                                    {
                                        var visible = clip.Bounds;
                                        visible.Inflate(0.01, 0.01);
                                        Assert.IsTrue(visible.Contains(bounds),
                                            $"{name} clipped by {parent.GetType().Name}: {bounds} / {clip.Bounds}; "
                                            + $"size {percent}, revealed {revealed}, long {longQuestion}.");
                                    }

                                    visual = parent;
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

            VerifyReviewPromptScroll_PreservesPrecisionDeltasAndMouseWheel();
        }
        finally
        {
            application.Shutdown();
        }
    }

    private void VerifyReviewPromptScroll_PreservesPrecisionDeltasAndMouseWheel()
    {
        var prompt = ReviewPromptWindow.CreatePreview(Store);
        try
        {
            Control<TextBlock>(prompt, "QuestionTextBlock").Text =
                string.Join("\n", Enumerable.Repeat("Long question content", 100));
            prompt.Show();
            var scroll = Control<ScrollViewer>(prompt, "QuestionScrollViewer");
            var content = Control<TextBlock>(prompt, "QuestionTextBlock");
            var indicator = Control<FrameworkElement>(prompt, "QuestionScrollIndicator");
            foreach (var percent in new[] { 100, 150 })
            {
                prompt.SetSizePercent(percent);
                prompt.UpdateLayout();
                scroll.ScrollToTop();
                prompt.UpdateLayout();
                Assert.IsGreaterThan(100d, scroll.ScrollableHeight);

                Scroll(-120);
                prompt.UpdateLayout();
                Assert.AreEqual(48d, scroll.VerticalOffset, 0.01);
                Scroll(120);
                prompt.UpdateLayout();
                Assert.AreEqual(0d, scroll.VerticalOffset, 0.01);

                Scroll(-1);
                prompt.UpdateLayout();
                Assert.AreEqual(0.4, scroll.VerticalOffset, 0.01);
                Assert.AreEqual(Visibility.Visible, indicator.Visibility);

                // Multiple events may arrive before WPF processes its queued scroll commands.
                for (var i = 0; i < 4; i++)
                {
                    Scroll(-15);
                }

                prompt.UpdateLayout();
                Assert.AreEqual(24.4, scroll.VerticalOffset, 0.01);
                Scroll(1);
                prompt.UpdateLayout();
                Assert.AreEqual(24d, scroll.VerticalOffset, 0.01);

                scroll.ScrollToBottom();
                prompt.UpdateLayout();
                Scroll(-15);
                Scroll(15);
                prompt.UpdateLayout();
                Assert.AreEqual(scroll.ScrollableHeight - 6, scroll.VerticalOffset, 0.01);
                Scroll(-15);
                prompt.UpdateLayout();
                Assert.AreEqual(scroll.ScrollableHeight, scroll.VerticalOffset, 0.01);
                Assert.AreEqual(Visibility.Collapsed, indicator.Visibility);

                scroll.ScrollToTop();
                prompt.UpdateLayout();
                Scroll(15);
                Scroll(-15);
                prompt.UpdateLayout();
                Assert.AreEqual(6d, scroll.VerticalOffset, 0.01);
            }

            void Scroll(int delta)
            {
                var args = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta)
                {
                    RoutedEvent = Mouse.PreviewMouseWheelEvent
                };
                content.RaiseEvent(args);
                if (!args.Handled)
                {
                    args.RoutedEvent = Mouse.MouseWheelEvent;
                    content.RaiseEvent(args);
                }
            }
        }
        finally
        {
            prompt.CloseIfOpen();
        }
    }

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
