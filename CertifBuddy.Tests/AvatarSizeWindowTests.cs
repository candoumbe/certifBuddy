using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CertifBuddy.Core;
using CertifBuddy.Desktop;

namespace CertifBuddy.Tests;

public sealed partial class PackageQuestionsWindowTests
{
    private void VerifyAvatarSizeSliders_ApplyIndependentlyAndRestoreSavedSizes()
    {
        var originalSettings = Store.GetSettings();
        Store.SaveSettings(originalSettings with
        {
            AvatarSizePercent = 150,
            BubbleSizePercent = 80,
            PauseDuringTeamsMeetings = false
        });
        var companions = Application.Current.Windows.OfType<CompanionWindow>().ToHashSet();
        var window = new MainWindow(new AssistantSession(initiallyActive: true), Store, () => false);
        try
        {
            var companion = Application.Current.Windows.OfType<CompanionWindow>()
                .Single(candidate => !companions.Contains(candidate));
            var avatar = Control<Slider>(window, "AvatarSizeSlider");
            var bubble = Control<Slider>(window, "BubbleSizeSlider");
            var previewButton = Control<Button>(window, "BubblePreviewButton");
            var page = Control<Border>(window, "CompanionSettingsPageContent");
            var pageStack = Assert.IsInstanceOfType<StackPanel>(
                Assert.IsInstanceOfType<ScrollViewer>(page.Child).Content);
            var sizeCard = pageStack.Children.OfType<Border>().First();
            Assert.IsTrue(IsDescendantOf(avatar, sizeCard), "The size settings are the first card of the page.");
            Assert.IsTrue(IsDescendantOf(previewButton, sizeCard));
            Assert.AreEqual(0, Grid.GetColumn((UIElement)avatar.Parent));
            Assert.AreEqual(2, Grid.GetColumn((UIElement)bubble.Parent), "The two sliders are side by side.");
            Assert.IsTrue(IsDescendantOf(avatar, page));
            Assert.IsTrue(IsDescendantOf(bubble, page));
            Assert.AreEqual(50d, avatar.Minimum);
            Assert.AreEqual(200d, avatar.Maximum);
            Assert.AreEqual(50d, bubble.Minimum);
            Assert.AreEqual(200d, bubble.Maximum);
            Assert.AreEqual("Taille de l’avatar", AutomationProperties.GetName(avatar));
            Assert.AreEqual("Taille de la bulle", AutomationProperties.GetName(bubble));
            Assert.AreEqual(150d, avatar.Value);
            Assert.AreEqual(80d, bubble.Value);
            foreach (var slider in new[] { avatar, bubble })
            {
                Assert.AreEqual(1d, slider.TickFrequency);
                Assert.AreEqual(1d, slider.SmallChange);
                Assert.AreEqual(1d, slider.LargeChange);
                Assert.IsTrue(slider.IsSnapToTickEnabled);
            }
            Slider.IncreaseSmall.Execute(null, avatar);
            Assert.AreEqual(151d, avatar.Value);
            Assert.AreEqual(151, Store.GetSettings().AvatarSizePercent);
            Assert.AreEqual(80, Store.GetSettings().BubbleSizePercent);
            Slider.IncreaseLarge.Execute(null, bubble);
            Assert.AreEqual(81d, bubble.Value);
            Assert.AreEqual(81, Store.GetSettings().BubbleSizePercent);
            Slider.DecreaseSmall.Execute(null, avatar);
            Slider.DecreaseLarge.Execute(null, bubble);
            Assert.AreEqual(150d, avatar.Value);
            Assert.AreEqual(80d, bubble.Value);
            Assert.AreEqual(192d, companion.Width);
            Assert.AreEqual(192d, companion.Height);

            companion.Show();
            companion.UpdateLayout();
            var image = Assert.IsInstanceOfType<Image>(companion.CharacterControl.FindName("CharacterImage"));
            Assert.AreEqual(192d, image.ActualWidth);
            avatar.Value = 200;
            companion.UpdateLayout();
            Assert.AreEqual(256d, companion.Width);
            Assert.AreEqual(256d, image.ActualWidth);
            Assert.AreEqual(200, Store.GetSettings().AvatarSizePercent);
            Assert.AreEqual(80, Store.GetSettings().BubbleSizePercent);
            Assert.IsGreaterThanOrEqualTo(companion.WorkArea.Left, companion.Bounds.Left);
            Assert.IsLessThanOrEqualTo(companion.WorkArea.Right, companion.Bounds.Right);
            Assert.IsLessThanOrEqualTo(companion.WorkArea.Bottom, companion.Bounds.Bottom);

            var avatarText = Control<TextBox>(window, "AvatarSizeTextBox");
            var bubbleText = Control<TextBox>(window, "BubbleSizeTextBox");
            var avatarValidation = Control<TextBlock>(window, "AvatarSizeValidationText");
            Assert.AreEqual("200", avatarText.Text, "Moving the slider updates the typed value.");
            Assert.AreEqual("80", bubbleText.Text);
            Assert.AreEqual("Taille de l’avatar, en pourcentage", AutomationProperties.GetName(avatarText));

            avatarText.Text = "175";
            avatarText.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
            companion.UpdateLayout();
            Assert.AreEqual(175d, avatar.Value);
            Assert.AreEqual(175, Store.GetSettings().AvatarSizePercent);
            Assert.AreEqual(224d, companion.Width);
            Assert.AreEqual(Visibility.Collapsed, avatarValidation.Visibility);

            avatarText.Text = "300";
            avatarText.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
            Assert.AreEqual(200d, avatar.Value);
            Assert.AreEqual("200", avatarText.Text);
            Assert.AreEqual(Visibility.Visible, avatarValidation.Visibility);
            Assert.AreEqual(UiText.Format("SizeAdjusted", "fr", 200), avatarValidation.Text);

            avatarText.Text = string.Empty;
            avatarText.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
            Assert.AreEqual(200d, avatar.Value);
            Assert.AreEqual("200", avatarText.Text);
            Assert.AreEqual(UiText.Get("SizeInvalidNumber", "fr"), avatarValidation.Text);
            avatar.Value = 199;
            Assert.AreEqual(Visibility.Collapsed, avatarValidation.Visibility, "A valid slider move clears the error.");
            avatar.Value = 200;

            var keySource = PresentationSource.FromVisual(companion)!;
            bubbleText.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, keySource, 0, Key.Up)
            {
                RoutedEvent = Keyboard.PreviewKeyDownEvent
            });
            Assert.AreEqual(81d, bubble.Value);
            Assert.AreEqual("81", bubbleText.Text);
            bubbleText.Text = "79";
            bubbleText.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, keySource, 0, Key.Enter)
            {
                RoutedEvent = Keyboard.PreviewKeyDownEvent
            });
            Assert.AreEqual(79d, bubble.Value);
            Assert.AreEqual(79, Store.GetSettings().BubbleSizePercent);
            bubbleText.Text = "12";
            bubbleText.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, keySource, 0, Key.Escape)
            {
                RoutedEvent = Keyboard.PreviewKeyDownEvent
            });
            Assert.AreEqual("79", bubbleText.Text, "Escape restores the applied value.");
            Assert.AreEqual(79d, bubble.Value);
            bubble.Value = 80;

            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
            var reviewEventsBefore = QueryInt32("SELECT COUNT(*) FROM review_events;");
            Assert.AreEqual(UiText.Get("BubblePreviewHint", "fr"), previewButton.ToolTip);
            Control<Button>(window, "NavigationSettingsButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Control<RadioButton>(window, "SettingsCompanionTab").IsChecked = true;
            var presetGrid = Control<WrapPanel>(window, "AvatarPresetGrid");
            Assert.HasCount(AvatarStoryboard.PresetIds.Count, presetGrid.Children);
            foreach (var option in presetGrid.Children.OfType<RadioButton>())
            {
                Assert.AreEqual(162d, option.Width);
                Assert.AreEqual(162d, option.Height);
            }
            foreach (var (width, columns) in new[] { (700d, 4), (530d, 3), (880d, 5) })
            {
                presetGrid.Measure(new Size(width, double.PositiveInfinity));
                presetGrid.Arrange(new Rect(0, 0, width, presetGrid.DesiredSize.Height));
                var first = presetGrid.Children[0].TranslatePoint(new Point(), presetGrid);
                var lastInRow = presetGrid.Children[columns - 1].TranslatePoint(new Point(), presetGrid);
                var nextRow = presetGrid.Children[columns].TranslatePoint(new Point(), presetGrid);
                Assert.AreEqual(first.Y, lastInRow.Y, 0.01);
                Assert.IsGreaterThan(first.Y, nextRow.Y);
                foreach (var option in presetGrid.Children.OfType<RadioButton>())
                {
                    Assert.AreEqual(162d, option.ActualWidth, 0.5, "Layout rounding may snap to a physical pixel.");
                    Assert.AreEqual(option.ActualWidth, option.ActualHeight, 0.01);
                }
            }
            Assert.IsNull(window.FindName("ApplyAvatarPresetButton"));
            Assert.IsNull(window.FindName("CancelAvatarPresetButton"));
            Assert.AreEqual(originalSettings.AvatarPresetId, Store.GetSettings().AvatarPresetId,
                "Initializing the previews preserves the saved avatar.");
            var originalAvatar = presetGrid.Children.OfType<RadioButton>()
                .Single(option => option.IsChecked == true);
            var alternateAvatar = presetGrid.Children.OfType<RadioButton>()
                .First(option => option.IsEnabled && option.IsChecked != true);
            alternateAvatar.IsChecked = true;
            Assert.AreEqual((string)alternateAvatar.Tag, Store.GetSettings().AvatarPresetId);
            Assert.AreSame(
                VisualDescendants(alternateAvatar).OfType<PixelArtCharacterControl>()
                    .Single().Preset,
                companion.CharacterControl.Preset, "Selection applies the avatar immediately.");
            originalAvatar.IsChecked = true;
            Assert.AreEqual(originalSettings.AvatarPresetId, Store.GetSettings().AvatarPresetId);
            Assert.AreEqual("Aperçu de la bulle", previewButton.Content);
            previewButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var preview = Application.Current.Windows.OfType<ReviewPromptWindow>().Single();
            Assert.IsTrue(preview.IsPreview);
            Assert.IsTrue(preview.IsVisible);
            preview.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
            Assert.AreEqual("Masquer l’aperçu", previewButton.Content);
            Assert.AreEqual("Aperçu de la bulle", Control<TextBlock>(preview, "BubbleTitleTextBlock").Text);
            Assert.AreEqual(UiText.Get("BubblePreviewQuestion", "fr"), Control<TextBlock>(preview, "QuestionTextBlock").Text);
            Assert.AreEqual(400d, preview.Width, 1d);
            bubble.Value = 100;
            Assert.AreEqual(500d, preview.Width, 1d, "The preview follows the bubble slider.");
            avatar.Value = 150;
            Assert.AreEqual(companion.Bounds.Top + companion.Bounds.Height / 2,
                preview.Top + preview.ActualHeight / 2, preview.ActualHeight / 2 + 1,
                "The preview stays next to the resized companion.");

            Control<Button>(preview, "RevealAnswerButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual(Visibility.Collapsed, Control<Button>(preview, "EditCardButton").Visibility);
            Control<Button>(preview, "GoodButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsFalse(preview.IsVisible, "Answer buttons close the preview.");
            Assert.AreEqual(reviewEventsBefore, QueryInt32("SELECT COUNT(*) FROM review_events;"));
            Assert.AreEqual("Aperçu de la bulle", previewButton.Content);

            previewButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            preview = Application.Current.Windows.OfType<ReviewPromptWindow>().Single();
            previewButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsFalse(preview.IsVisible, "The button toggles the preview off.");
            previewButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            preview = Application.Current.Windows.OfType<ReviewPromptWindow>().Single();
            Control<Button>(window, "NavigationHomeButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsFalse(preview.IsVisible, "Leaving the Avatar page closes the preview.");
            Assert.AreEqual(reviewEventsBefore, QueryInt32("SELECT COUNT(*) FROM review_events;"));
            bubble.Value = 80;
            avatar.Value = 200;

            Control<Button>(window, "PresentReviewButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var prompt = Application.Current.Windows.OfType<ReviewPromptWindow>().Single();
            Assert.IsFalse(prompt.IsPreview);
            Assert.IsFalse(previewButton.IsEnabled, "No preview while a real question is displayed.");
            Assert.AreEqual(UiText.Get("BubblePreviewUnavailable", "fr"), previewButton.ToolTip);
            Assert.AreEqual(400d, prompt.Width, 1d);
            bubble.Value = 150;
            prompt.UpdateLayout();
            Assert.AreEqual(150, Store.GetSettings().BubbleSizePercent);
            Assert.AreEqual(200, Store.GetSettings().AvatarSizePercent);
            var transform = Assert.IsInstanceOfType<ScaleTransform>(
                Control<Grid>(prompt, "BubbleContent").LayoutTransform);
            var expectedScale = Math.Min(1.5,
                Math.Min(companion.WorkArea.Width / 500, companion.WorkArea.Height / 620));
            Assert.AreEqual(expectedScale, transform.ScaleX, 0.0001);
            Assert.AreEqual(transform.ScaleX, transform.ScaleY);
            Assert.AreEqual(500 * transform.ScaleX, prompt.Width, 1d);
            Assert.AreEqual(256d, companion.Width);

            prompt.PlaceNextTo(new ScreenRect(300, 180, 128, 128), new ScreenRect(0, 0, 640, 480));
            prompt.UpdateLayout();
            Assert.AreEqual(480d, prompt.MaxHeight, 0.01);
            Assert.IsGreaterThanOrEqualTo(0d, prompt.Left);
            Assert.IsGreaterThanOrEqualTo(0d, prompt.Top);
            Assert.IsLessThanOrEqualTo(640.01, prompt.Left + prompt.ActualWidth);
            Assert.IsLessThanOrEqualTo(480.01, prompt.Top + prompt.ActualHeight);
            prompt.CloseIfOpen();
            Assert.IsTrue(previewButton.IsEnabled);
            Assert.AreEqual(UiText.Get("BubblePreviewHint", "fr"), previewButton.ToolTip);

            Control<ComboBox>(window, "UiLanguageComboBox").SelectedValue = "en";
            Assert.AreEqual("Avatar size", AutomationProperties.GetName(avatar));
            Assert.AreEqual("Bubble size", AutomationProperties.GetName(bubble));
            Assert.AreEqual("Avatar size, in percent", AutomationProperties.GetName(avatarText));
            Assert.AreEqual("Preview bubble", previewButton.Content);
        }
        finally
        {
            window.Close();
            Store.SaveSettings(originalSettings);
            UiResources.SetLanguage(originalSettings.UiLanguage);
        }
    }
}
