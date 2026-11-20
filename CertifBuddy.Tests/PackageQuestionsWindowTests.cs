using System.Runtime.ExceptionServices;
using System.Windows.Automation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CertifBuddy.Core;
using CertifBuddy.Desktop;

namespace CertifBuddy.Tests;

[TestClass]
[DoNotParallelize]
public sealed partial class PackageQuestionsWindowTests : LocalStoreTestBase
{
    [WpfApplicationTestMethod]
    public void MainWindow_InitialSizeFitsAvailableScreen()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MainWindow? window = null;
        try
        {
            window = new MainWindow(new AssistantSession(), Store, () => false);
            foreach (var (workArea, expectedWidth, expectedHeight) in new[]
            {
                (new Rect(0, 0, 1920, 1040), 1000.0, 760.0),
                (new Rect(0, 0, 1366, 728), 1000.0, 655.2),
                (new Rect(0, 0, 1024, 560), 921.6, 504.0),
                (new Rect(-800, 40, 800, 480), 720.0, 432.0)
            })
            {
                window.SetInitialWindowBounds(workArea);
                Assert.AreEqual(expectedWidth, window.Width, 0.01);
                Assert.AreEqual(expectedHeight, window.Height, 0.01);
                Assert.IsLessThanOrEqualTo(window.Width, window.MinWidth);
                Assert.IsLessThanOrEqualTo(window.Height, window.MinHeight);
                Assert.AreEqual(workArea.Left + (workArea.Width - window.Width) / 2, window.Left, 0.01);
                Assert.AreEqual(workArea.Top + (workArea.Height - window.Height) / 2, window.Top, 0.01);
            }

            window.Show();
            window.UpdateLayout();
            var screen = ScreenMonitors.GetAll(window).Single(monitor =>
                window.Left >= monitor.WorkArea.Left - 1
                && window.Top >= monitor.WorkArea.Top - 1
                && window.Left + window.ActualWidth <= monitor.WorkArea.Right + 1
                && window.Top + window.ActualHeight <= monitor.WorkArea.Bottom + 1).WorkArea;
            Assert.IsGreaterThanOrEqualTo(screen.Left - 1, window.Left);
            Assert.IsGreaterThanOrEqualTo(screen.Top - 1, window.Top);
            Assert.IsLessThanOrEqualTo(screen.Right + 1, window.Left + window.ActualWidth);
            Assert.IsLessThanOrEqualTo(screen.Bottom + 1, window.Top + window.ActualHeight);
            Assert.IsTrue(double.IsPositiveInfinity(window.MaxHeight));
        }
        finally
        {
            window?.Close();
        }
    }

    [WpfApplicationTestMethod]
    public void ManageQuestionsAndReviewPrompt_SelectionPersistsAndShowsPackageOrigin()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        // Colours are published by the theme; the light scheme keeps the assertions independent of Windows.
        MagellanTheme.SetPreference(ThemePreference.Light);
        MainWindow? main = null;
        try
        {
            var first = CreatePackageData(1);
            var second = CreatePackageData(2);
            Store.CreatePackage(first.Package, first.Cards, first.Package.CreatedAt);
            Store.CreatePackage(second.Package, second.Cards, second.Package.CreatedAt);
            Store.SaveSettings(Store.GetSettings() with { ActivePackageId = first.Package.Id });
            Uri? openedExternalLink = null;
            main = new MainWindow(new AssistantSession(), Store, () => false,
                openExternalLink: uri => openedExternalLink = uri);
            main.Show();
            VerifyCompanionContextMenu_ClosesOnApplicationDeactivation();
            VerifyStackedLevelStatistics(main);
            var resources = Control<Button>(main, "NavigationOtherResourcesButton");
            var navigation = Assert.IsInstanceOfType<StackPanel>(resources.Parent);
            var settingsButton = Control<Button>(main, "NavigationSettingsButton");
            Assert.AreSame(settingsButton, navigation.Children[
                navigation.Children.IndexOf(resources) + 1]);
            Assert.AreEqual("Autres ressources — redirection externe",
                System.Windows.Automation.AutomationProperties.GetName(resources));
            Assert.AreEqual("\uE8A7", Control<TextBlock>(main, "OtherResourcesExternalLinkIcon").Text);
            Assert.AreEqual("Ouvre le wiki Certifications Azure DevOps dans votre navigateur par défaut.",
                resources.ToolTip);
            settingsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Control<RadioButton>(main, "SettingsCompanionTab").IsChecked = true;
            resources.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual(
                "https://dev.azure.com/exakis-lyn-log-net/Exakis%20-%20Collectif%20Industrialisation%20et%20Amelioration/_wiki/wikis/Exakis%20-%20CIA%20Wiki/53/Certifications",
                openedExternalLink?.AbsoluteUri);
            Assert.AreEqual(Visibility.Visible,
                Control<FrameworkElement>(main, "CompanionSettingsPageContent").Visibility);
            var multiPackagePrompt = new ReviewPromptWindow(second.Cards[0], Store, second.Package.Name);
            var singlePackagePrompt = new ReviewPromptWindow(first.Cards[0], Store);
            var seriesPrompt = new ReviewPromptWindow(first.Cards[0], Store);
            var imageOnlyPrompt = new ReviewPromptWindow(
                first.Cards[0] with
                {
                    Question = string.Empty,
                    ImageData = CreatePngImage(1200, 800),
                    AnswerImageData = CreatePngImage()
                },
                Store);
            try
            {
                var origin = Control<TextBlock>(multiPackagePrompt, "PackageOriginTextBlock");
                Assert.AreEqual(Visibility.Visible, origin.Visibility);
                Assert.AreEqual(
                    UiText.Format("ReviewPackageOrigin", UiResources.CurrentLanguage, second.Package.Name),
                    origin.Text);
                Assert.AreEqual(
                    Visibility.Collapsed,
                    Control<TextBlock>(singlePackagePrompt, "PackageOriginTextBlock").Visibility);
                var reviewCounter = Control<TextBlock>(seriesPrompt, "ReviewCounterTextBlock");
                Assert.AreEqual(Visibility.Collapsed, reviewCounter.Visibility);
                seriesPrompt.SetReviewCounter(1);
                Assert.AreEqual("1", reviewCounter.Text);
                Assert.AreEqual(Visibility.Collapsed, reviewCounter.Visibility);
                seriesPrompt.SetReviewCounter(2);
                Assert.AreEqual("2", reviewCounter.Text);
                Assert.AreEqual(Visibility.Visible, reviewCounter.Visibility);
                seriesPrompt.SetReviewCounter(1, 5);
                Assert.AreEqual("1/5", reviewCounter.Text);
                Assert.AreEqual(Visibility.Visible, reviewCounter.Visibility);
                Assert.AreEqual(
                    Visibility.Collapsed,
                    Control<TextBlock>(imageOnlyPrompt, "QuestionTextBlock").Visibility);
                Assert.AreEqual(
                    Visibility.Visible,
                    Control<Image>(imageOnlyPrompt, "QuestionImage").Visibility);
                Assert.IsInstanceOfType<BitmapSource>(
                    Control<Image>(imageOnlyPrompt, "QuestionImage").Source);
                var questionImageButton = Control<Button>(imageOnlyPrompt, "QuestionImageEnlargeButton");
                Assert.AreEqual(Visibility.Visible, questionImageButton.Visibility);
                Assert.AreEqual(
                    UiText.Get("OpenImageLarger", UiResources.CurrentLanguage),
                    AutomationProperties.GetName(questionImageButton));
                var answerImageButton = Control<Button>(imageOnlyPrompt, "AnswerImageEnlargeButton");
                Assert.AreEqual(Visibility.Visible, answerImageButton.Visibility);
                Assert.IsFalse(answerImageButton.IsVisible);

                imageOnlyPrompt.Show();
                ImagePreviewWindow? openedPreview = null;
                RunModal(
                    imageOnlyPrompt,
                    () => questionImageButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),
                    child =>
                    {
                        openedPreview = Assert.IsInstanceOfType<ImagePreviewWindow>(child);
                        var previewImage = Control<Image>(openedPreview, "PreviewImage");
                        Assert.AreEqual(Stretch.Uniform, previewImage.Stretch);
                        var previewSource = Assert.IsInstanceOfType<BitmapSource>(previewImage.Source);
                        Assert.AreEqual(1000, previewSource.PixelWidth);
                        Assert.AreEqual(666, previewSource.PixelHeight);
                        var previewViewport = Control<Border>(openedPreview, "PreviewImageViewport");
                        Assert.IsLessThanOrEqualTo(previewViewport.ActualWidth, previewImage.ActualWidth);
                        Assert.IsLessThanOrEqualTo(previewViewport.ActualHeight, previewImage.ActualHeight);
                        var closePreviewButton = Control<Button>(openedPreview, "ClosePreviewButton");
                        Assert.AreEqual(
                            UiText.Get("CloseImagePreview", UiResources.CurrentLanguage),
                            AutomationProperties.GetName(closePreviewButton));
                        closePreviewButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Assert.IsFalse(openedPreview.IsVisible);
                    });
                Assert.IsNotNull(openedPreview);
                Assert.IsFalse(openedPreview.IsVisible);

                Control<Button>(imageOnlyPrompt, "RevealAnswerButton")
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.IsTrue(answerImageButton.IsVisible);
                RunModal(
                    imageOnlyPrompt,
                    () => answerImageButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),
                    child => openedPreview = Assert.IsInstanceOfType<ImagePreviewWindow>(child));
                Assert.IsNotNull(openedPreview);
                Assert.IsFalse(openedPreview.IsVisible);

                Assert.AreEqual(
                    Visibility.Collapsed,
                    Control<Button>(singlePackagePrompt, "QuestionImageEnlargeButton").Visibility);

                Assert.IsTrue(imageOnlyPrompt.ReplaceCard(second.Cards[0], second.Package.Name));
                Assert.IsTrue(imageOnlyPrompt.IsVisible);
                Assert.IsFalse(imageOnlyPrompt.IsClosing);
                Assert.IsTrue(imageOnlyPrompt.IsEnabled);
                Assert.AreEqual(second.Cards[0].Id, imageOnlyPrompt.CardId);
                Assert.AreEqual(second.Cards[0].Question,
                    Control<TextBlock>(imageOnlyPrompt, "QuestionTextBlock").Text);
                Assert.AreEqual(Visibility.Visible,
                    Control<Button>(imageOnlyPrompt, "RevealAnswerButton").Visibility);
                Assert.AreEqual(Visibility.Collapsed,
                    Control<Border>(imageOnlyPrompt, "AnswerPanel").Visibility);
                Assert.IsNull(imageOnlyPrompt.RecordedOutcome);
                Assert.IsTrue(Store.GetReviewEvents(first.Package.Id).Any(review =>
                    review.CardId == first.Cards[0].Id && review.Outcome == ReviewOutcome.Passed));
            }
            finally
            {
                imageOnlyPrompt.CloseIfOpen();
                multiPackagePrompt.CloseIfOpen();
                singlePackagePrompt.CloseIfOpen();
                seriesPrompt.CloseIfOpen();
            }

            VerifyReviewLevelPreviews(first.Package.Id);
            VerifyQcmReviewPrompts(first.Package.Id);
            VerifyReviewInvitationActions();
            VerifyDailyScheduleSettings(main);

            Assert.IsNull(main.FindName("PackageCardsList"), "The package page must not contain the questions.");
            Assert.IsNull(main.FindName("PackageNameTextBox"), "Package actions must not occupy space below the list.");
            Control<Button>(main, "NavigationPackagesButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            main.UpdateLayout();
            var packages = Control<ListBox>(main, "PackagesList");
            var packageFilter = Control<Button>(main, "SelectedPackagesFilterButton");
            Assert.AreEqual(2, packages.Items.Count);
            Assert.IsTrue(packageFilter.IsEnabled);
            packageFilter.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            main.UpdateLayout();
            Assert.AreEqual(1, packages.Items.Count);
            Assert.AreEqual("Tous les paquets", packageFilter.Content);
            var highlightedPackage = RowControl<Border>(packages, 0, "ReviewPackageHighlight");
            Assert.AreEqual(
                MagellanColorScheme.Light.SuccessSurface,
                ((SolidColorBrush)highlightedPackage.Background).Color);
            packageFilter.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            main.UpdateLayout();
            Assert.AreEqual(2, packages.Items.Count);
            Assert.AreEqual("Paquets sélectionnés", packageFilter.Content);

            var selectedIndex = Store.GetPackageSummaries()
                .Select((summary, index) => (summary, index))
                .Single(item => item.summary.Package.Id == second.Package.Id).index;
            var firstIndex = Store.GetPackageSummaries()
                .Select((summary, index) => (summary, index))
                .Single(item => item.summary.Package.Id == first.Package.Id).index;
            var manage = RowControl<Button>(packages, selectedIndex, "ManageQuestionsButton");
            Assert.IsTrue(manage.IsEnabled);
            Assert.IsTrue(RowControl<Button>(packages, selectedIndex, "SetActivePackageButton").IsEnabled);
            Assert.IsTrue(RowControl<Button>(packages, firstIndex, "SetActivePackageButton").IsEnabled);
            Assert.AreEqual("Gérer les cartes du paquet", manage.ToolTip);
            Assert.AreEqual("Cartes", manage.Content);
            Assert.AreEqual(
                $"Dernière modification : {second.Package.UpdatedAt.ToLocalTime().ToString("g", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))}",
                RowControl<TextBlock>(packages, selectedIndex, "PackageLastModifiedText").Text);
            var export = RowControl<Button>(packages, selectedIndex, "ExportPackageButton");
            Assert.IsTrue(export.IsEnabled);
            Assert.AreEqual("Exporter le deck .bdeck", export.ToolTip);
            Assert.AreEqual("Exporter le deck .bdeck",
                System.Windows.Automation.AutomationProperties.GetName(export));
            var actions = RowControl<StackPanel>(packages, selectedIndex, "PackageRowActions");
            CollectionAssert.AreEqual(
                new[] { "SetActivePackageButton", "ManageQuestionsButton", "ExportPackageButton", "RenamePackageButton", "DeletePackageButton" },
                actions.Children.OfType<Button>().Select(button => button.Name).ToArray());
            Control<Button>(main, "NavigationHomeButton").Focus();
            Assert.AreEqual(Visibility.Hidden, RowControl<StackPanel>(packages, selectedIndex, "PackageRowActions").Visibility);
            var row = (ListBoxItem)packages.ItemContainerGenerator.ContainerFromIndex(selectedIndex);
            row.Focus();
            Assert.AreEqual(Visibility.Visible, RowControl<StackPanel>(packages, selectedIndex, "PackageRowActions").Visibility);
            Assert.AreEqual(Visibility.Hidden, RowControl<StackPanel>(packages, firstIndex, "PackageRowActions").Visibility);
            Assert.IsTrue(manage.Focus(), "Row actions must be reachable with keyboard focus.");
            Assert.AreEqual(Visibility.Visible, RowControl<StackPanel>(packages, selectedIndex, "PackageRowActions").Visibility);
            packages.SelectedIndex = firstIndex;
            Assert.AreEqual(firstIndex, packages.SelectedIndex);

            RunModal(main, () => manage.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)), child =>
            {
                Assert.IsInstanceOfType<PackageQuestionsWindow>(child);
                Assert.AreSame(main, child.Owner);
                Assert.AreEqual(second.Package.Name, Control<TextBlock>(child, "PackageCardsHeading").Text);
                var cards = Control<ListBox>(child, "PackageCardsList");
                Assert.AreEqual(2, cards.Items.Count);
                Assert.IsTrue(Control<Button>(child, "AddCardButton").IsEnabled);
                Assert.IsFalse(Control<Button>(child, "EditCardButton").IsEnabled);
                Assert.IsFalse(Control<Button>(child, "DeleteCardButton").IsEnabled);
                Assert.AreEqual(string.Empty, Control<TextBlock>(child, "PackageCardsStatusText").Text);

                RunModal(child,
                    () => Control<Button>(child, "AddCardButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),
                    editor =>
                    {
                        Assert.IsInstanceOfType<CardEditorWindow>(editor);
                        Control<TextBox>(editor, "QuestionTextBox").Text = "New question";
                        Control<TextBox>(editor, "AnswerTextBox").Text = "New answer";
                        Control<Button>(editor, "SaveCardButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    });

                Assert.AreEqual(3, cards.Items.Count);
                Assert.AreEqual(2, cards.SelectedIndex);
                Assert.IsTrue(Control<Button>(child, "EditCardButton").IsEnabled);
                Assert.IsTrue(Control<Button>(child, "DeleteCardButton").IsEnabled);
                var created = Store.GetCards(second.Package.Id).Single(card => card.Question == "New question");
                Assert.AreEqual("New answer", created.Answer);
                Assert.AreEqual(3, Store.GetPackageSummaries().Single(
                    summary => summary.Package.Id == second.Package.Id).CardCount);

                RunModal(child,
                    () => Control<Button>(child, "EditCardButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),
                    editor =>
                    {
                        Assert.AreEqual("New question", Control<TextBox>(editor, "QuestionTextBox").Text);
                        Control<TextBox>(editor, "AnswerTextBox").Text = "Updated answer";
                        Control<Button>(editor, "SaveCardButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    });

                Assert.AreEqual("Updated answer", Store.GetCards(second.Package.Id).Single(
                    card => card.Id == created.Id).Answer);
                Assert.AreEqual(3, cards.Items.Count);
                cards.SelectedItem = null;
                Assert.IsFalse(Control<Button>(child, "EditCardButton").IsEnabled);
                Assert.IsFalse(Control<Button>(child, "DeleteCardButton").IsEnabled);
            });

            Assert.AreEqual(first.Package.Id, Store.GetSettings().ActivePackageId);
            Assert.HasCount(1, Store.GetCards(first.Package.Id));
            Assert.AreEqual(first.Cards[0].Answer, Store.GetCards(first.Package.Id)[0].Answer);
            Assert.AreEqual(selectedIndex, packages.SelectedIndex);
            var displayedCount = new TextBlock { DataContext = packages.SelectedItem };
            displayedCount.SetBinding(TextBlock.TextProperty, new Binding("Summary.CardCount"));
            Assert.AreEqual("3", displayedCount.Text);

            main.UpdateLayout();
            RunModal(main,
                () => RowControl<Button>(packages, selectedIndex, "RenamePackageButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),
                editor =>
                {
                    Assert.IsInstanceOfType<PackageRenameWindow>(editor);
                    Assert.AreEqual(second.Package.Name, Control<TextBox>(editor, "PackageNameTextBox").Text);
                    Control<TextBox>(editor, "PackageNameTextBox").Text = " ";
                    Control<Button>(editor, "SavePackageNameButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.IsTrue(editor.IsVisible);
                    Assert.AreEqual(Visibility.Visible, Control<TextBlock>(editor, "ValidationMessage").Visibility);
                    Control<TextBox>(editor, "PackageNameTextBox").Text = "  Renamed package  ";
                    Control<Button>(editor, "SavePackageNameButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                });
            Assert.AreEqual("Renamed package", Store.GetPackageSummaries().Single(
                summary => summary.Package.Id == second.Package.Id).Package.Name);
            Assert.AreEqual(first.Package.Name, Store.GetPackageSummaries().Single(
                summary => summary.Package.Id == first.Package.Id).Package.Name);
            main.UpdateLayout();
            var renamedIndex = Store.GetPackageSummaries().Select((summary, index) => (summary, index))
                .Single(item => item.summary.Package.Id == second.Package.Id).index;
            packages.SelectedItem = packages.Items.Cast<object>().First(item => item != packages.Items[renamedIndex]);
            RowControl<Button>(packages, renamedIndex, "SetActivePackageButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual(second.Package.Id, Store.GetSettings().ActivePackageId);
            CollectionAssert.AreEqual(
                new[] { first.Package.Id, second.Package.Id },
                Store.GetSettings().ReviewPackageIds!.ToArray());
            main.UpdateLayout();
            Assert.IsTrue(RowControl<Button>(packages, renamedIndex, "SetActivePackageButton").IsEnabled);

            var tags = Control<ItemsControl>(main, "SelectedReviewPackageTags");
            Assert.AreEqual(2, tags.Items.Count);
            CollectionAssert.AreEquivalent(
                new[] { first.Package.Name, "Renamed package" },
                VisualDescendants(tags).OfType<Button>()
                    .Select(button => System.Windows.Automation.AutomationProperties.GetName(button))
                    .ToArray());
            var search = Control<TextBox>(main, "PackagesSearchTextBox");
            search.Text = first.Package.Name;
            main.UpdateLayout();
            Assert.AreEqual(1, packages.Items.Count);
            Assert.AreEqual(2, tags.Items.Count, "Search must not hide selected package tags.");
            var removeSecond = VisualDescendants(tags).OfType<Button>().Single(button =>
                System.Windows.Automation.AutomationProperties.GetName(button) == "Renamed package");
            removeSecond.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            main.UpdateLayout();
            Assert.AreEqual(first.Package.Id, Store.GetSettings().ActivePackageId);
            Assert.IsNull(Store.GetSettings().ReviewPackageIds);
            Assert.AreEqual(1, tags.Items.Count);
            Assert.AreEqual(first.Package.Name,
                System.Windows.Automation.AutomationProperties.GetName(
                    VisualDescendants(tags).OfType<Button>().Single()));
            Assert.HasCount(3, Store.GetCards(second.Package.Id),
                "Removing a tag must not delete its package or cards.");
            removeSecond.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsNull(Store.GetSettings().ReviewPackageIds,
                "A stale removal action must not select the package again.");
            main.UpdateLayout();

            packageFilter.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            main.UpdateLayout();
            VisualDescendants(tags).OfType<Button>().Single()
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            main.UpdateLayout();
            Assert.AreEqual(0, tags.Items.Count);
            Assert.AreEqual(Visibility.Collapsed, tags.Visibility);
            Assert.AreEqual(0, packages.Items.Count);
            Assert.IsNull(Store.GetSettings().ActivePackageId);
            Assert.AreEqual(UiText.Get("NoReviewPackagesSelected", "fr"),
                Control<TextBlock>(main, "PackageListStatusText").Text);
            Assert.HasCount(1, Store.GetCards(first.Package.Id));

            packageFilter.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            main.UpdateLayout();
            RowControl<Button>(packages, 0, "SetActivePackageButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            search.Clear();
            main.UpdateLayout();
            Assert.AreEqual(1, tags.Items.Count);
            Assert.AreEqual(first.Package.Id, Store.GetSettings().ActivePackageId);

            var empty = CreatePackageData(1);
            Store.CreatePackage(empty.Package, empty.Cards, empty.Package.CreatedAt);
            Assert.IsTrue(Store.DeleteCard(empty.Package.Id, empty.Cards[0].Id));
            var emptyWindow = new PackageQuestionsWindow(Store, empty.Package, "fr");
            try
            {
                Assert.AreEqual(0, Control<ListBox>(emptyWindow, "PackageCardsList").Items.Count);
                Assert.AreEqual(UiText.Get("PackageHasNoCards", "fr"),
                    Control<TextBlock>(emptyWindow, "PackageCardsStatusText").Text);
                Assert.IsTrue(Control<Button>(emptyWindow, "AddCardButton").IsEnabled);
                Assert.IsFalse(Control<Button>(emptyWindow, "EditCardButton").IsEnabled);
                Assert.IsFalse(Control<Button>(emptyWindow, "DeleteCardButton").IsEnabled);
            }
            finally
            {
                emptyWindow.Close();
            }

            VerifyCompanionMovement_RefreshesMonitorBeforePlacingQuestion(first.Cards[0]);
            VerifyReviewPromptTail_TracksCompanionAtScreenEdgesAndAfterResizing(first.Cards[0]);
            VerifyReviewPromptScroll_PreservesPrecisionDeltasAndMouseWheel();
            VerifyAvatarSizeSliders_ApplyIndependentlyAndRestoreSavedSizes();
            VerifyOptionsAndTeamsBehavior();
            VerifyTrayIconBehavior();
            VerifyPackageFrequencies_ValidatesSavesCancelsAndRebalancesSelection();
            VerifyLibrary_ViewsCardsDownloadsPackagesAndTracksDownloadedEntries();
        }
        finally
        {
            main?.Close();
        }
    }

    [WpfApplicationTestMethod]
    public void ImageEnlargement_DisplaysEntireImageAndClosesFromButton()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        UiResources.SetLanguage(UiResources.CurrentLanguage);

        var packageData = CreatePackageData(1);
        var card = packageData.Cards[0] with
        {
            ImageData = CreatePngImage(1200, 800),
            AnswerImageData = CreatePngImage(800, 1200)
        };
        Store.CreatePackage(packageData.Package, [card], packageData.Package.CreatedAt);
        var prompt = new ReviewPromptWindow(card, Store);
        try
        {
            prompt.Show();
            var questionImageButton = Control<Button>(prompt, "QuestionImageEnlargeButton");
            RunModal(
                prompt,
                () => questionImageButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),
                child =>
                {
                    var preview = Assert.IsInstanceOfType<ImagePreviewWindow>(child);
                    var image = Control<Image>(preview, "PreviewImage");
                    Assert.AreEqual(Stretch.Uniform, image.Stretch);
                    var source = Assert.IsInstanceOfType<BitmapSource>(image.Source);
                    Assert.AreEqual(1000, source.PixelWidth);
                    Assert.AreEqual(666, source.PixelHeight);
                    var viewport = Control<Border>(preview, "PreviewImageViewport");
                    Assert.AreEqual(source.PixelWidth / (double)source.PixelHeight,
                        (viewport.ActualWidth - 24) / (viewport.ActualHeight - 24),
                        0.01);
                    Assert.IsLessThanOrEqualTo(viewport.ActualWidth, image.ActualWidth);
                    Assert.IsLessThanOrEqualTo(viewport.ActualHeight, image.ActualHeight);

                    var closeButton = Control<Button>(preview, "ClosePreviewButton");
                    Assert.AreEqual(
                        UiText.Get("CloseImagePreview", UiResources.CurrentLanguage),
                        AutomationProperties.GetName(closeButton));
                    closeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.IsFalse(preview.IsVisible);
                });

            Control<Button>(prompt, "RevealAnswerButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var answerImageButton = Control<Button>(prompt, "AnswerImageEnlargeButton");
            Assert.IsTrue(answerImageButton.IsVisible);
            RunModal(
                prompt,
                () => answerImageButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),
                child =>
                {
                    var preview = Assert.IsInstanceOfType<ImagePreviewWindow>(child);
                    var image = Control<Image>(preview, "PreviewImage");
                    Assert.AreEqual(Stretch.Uniform, image.Stretch);
                    var source = Assert.IsInstanceOfType<BitmapSource>(image.Source);
                    Assert.AreEqual(1000, source.PixelWidth);
                    Assert.AreEqual(1500, source.PixelHeight);
                    var viewport = Control<Border>(preview, "PreviewImageViewport");
                    Assert.AreEqual(source.PixelWidth / (double)source.PixelHeight,
                        (viewport.ActualWidth - 24) / (viewport.ActualHeight - 24),
                        0.01);

                    Control<Button>(preview, "ClosePreviewButton")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.IsFalse(preview.IsVisible);
                });
        }
        finally
        {
            prompt.CloseIfOpen();
        }
    }

    [WpfApplicationTestMethod]
    public void PackageQuestionsWindow_ShowsLanguageAtPackageLevelInsteadOfOnEachCard()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        var previousLanguage = UiResources.CurrentLanguage;
        try
        {
            foreach (var uiLanguage in new[] { "fr", "en" })
            {
                UiResources.SetLanguage(uiLanguage);
                foreach (var language in new string?[] { "en-US", null })
                {
                    var data = CreatePackageData(2);
                    var package = data.Package with { Language = language };
                    Store.CreatePackage(package, data.Cards, package.CreatedAt);
                    var window = new PackageQuestionsWindow(Store, package, uiLanguage);
                    try
                    {
                        window.Show();
                        window.UpdateLayout();
                        var header = Control<TextBlock>(window, "PackageLanguageText");
                        Assert.AreEqual(language is null ? Visibility.Collapsed : Visibility.Visible, header.Visibility);
                        if (language is not null)
                        {
                            Assert.AreEqual(UiText.Get("LanguagePrefix", uiLanguage) + language, header.Text);
                        }

                        var cards = Control<ListBox>(window, "PackageCardsList");
                        for (var index = 0; index < data.Cards.Count; index++)
                        {
                            var metadata = RowControl<TextBlock>(cards, index, "CardTagsText");
                            Assert.AreEqual(UiText.Get("CardTagsPrefix", uiLanguage)
                                + string.Join(", ", data.Cards[index].Tags),
                                new TextRange(metadata.ContentStart, metadata.ContentEnd).Text);
                        }
                    }
                    finally
                    {
                        window.Close();
                    }
                }
            }
        }
        finally
        {
            UiResources.SetLanguage(previousLanguage);
        }
    }

    [WpfApplicationTestMethod]
    public void PackageQuestionsWindow_Search_FiltersCardContentAndHandlesNoMatches()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        var previousLanguage = UiResources.CurrentLanguage;
        UiResources.SetLanguage("fr");
        PackageQuestionsWindow? window = null;
        try
        {
            var data = CreatePackageData(2);
            Store.CreatePackage(data.Package, data.Cards, data.Package.CreatedAt);
            window = new PackageQuestionsWindow(Store, data.Package, "fr");

            var cards = Control<ListBox>(window, "PackageCardsList");
            var search = Control<TextBox>(window, "PackageCardsSearchTextBox");
            Assert.AreEqual("Rechercher dans les cartes",
                System.Windows.Automation.AutomationProperties.GetName(search));
            Assert.AreEqual(2, cards.Items.Count);

            search.Text = "question 1";
            Assert.AreEqual(1, cards.Items.Count);

            search.Text = "aNsWeR 1";
            Assert.AreEqual(1, cards.Items.Count);

            search.Text = "AN EXPLANATION";
            Assert.AreEqual(1, cards.Items.Count);

            search.Text = "last";
            Assert.AreEqual(1, cards.Items.Count);

            search.Text = "no matching card";
            Assert.AreEqual(0, cards.Items.Count);
            Assert.AreEqual(UiText.Get("NoCardsMatchSearch", "fr"),
                Control<TextBlock>(window, "PackageCardsStatusText").Text);
            Assert.IsTrue(Control<Button>(window, "AddCardButton").IsEnabled,
                "Searching must not make the add-card limit depend on filtered results.");

            search.Clear();
            Assert.AreEqual(2, cards.Items.Count);
            Assert.AreEqual(string.Empty, Control<TextBlock>(window, "PackageCardsStatusText").Text);
            VerifyCardLevelsDisplayFilterAndEditPreservingSchedule();
        }
        finally
        {
            window?.Close();
            UiResources.SetLanguage(previousLanguage);
        }
    }

    private void VerifyCardLevelsDisplayFilterAndEditPreservingSchedule()
    {
        PackageQuestionsWindow? window = null;
        try
        {
            var data = CreatePackageData(7);
            Store.CreatePackage(data.Package, data.Cards, data.Package.CreatedAt);
            for (var level = 0; level <= 6; level++)
            {
                var card = data.Cards[level];
                Store.UpdateCard(card.Id,
                    new CardContent(card.Question, card.Answer, null, null, []), level);
            }
            window = new PackageQuestionsWindow(Store, data.Package, "fr");
            window.Show();
            var cards = Control<ListBox>(window, "PackageCardsList");
            var filter = Control<ComboBox>(window, "PackageCardsLevelFilter");
            var search = Control<TextBox>(window, "PackageCardsSearchTextBox");
            Assert.AreEqual(7, cards.Items.Count);
            Assert.AreEqual("Tous les niveaux", filter.Items[0]);
            Assert.AreEqual("Filtrer les cartes par niveau", AutomationProperties.GetName(filter));
            for (var level = 0; level <= 4; level++)
            {
                filter.SelectedIndex = level + 1;
                window.UpdateLayout();
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                Assert.AreEqual(1, cards.Items.Count);
                var displayedQuestion = new TextBlock { DataContext = cards.Items[0] };
                displayedQuestion.SetBinding(TextBlock.TextProperty, new Binding("Question"));
                Assert.AreEqual(data.Cards[level].Question, displayedQuestion.Text);
                var levelText = RowControl<TextBlock>(cards, 0, "CardReviewLevelText");
                Assert.AreEqual($"Niveau : {level}",
                    new TextRange(levelText.ContentStart, levelText.ContentEnd).Text);
            }
            filter.SelectedIndex = 6;
            window.UpdateLayout();
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Assert.AreEqual(2, cards.Items.Count, "The highest filter includes levels five and above.");

            search.Text = data.Cards[0].Question;
            Assert.AreEqual(0, cards.Items.Count);
            Assert.AreEqual(UiText.Get("NoCardsMatchSearch", "fr"),
                Control<TextBlock>(window, "PackageCardsStatusText").Text);
            filter.SelectedIndex = 1;
            Assert.AreEqual(1, cards.Items.Count);
            search.Clear();
            filter.SelectedIndex = 0;
            Assert.AreEqual(7, cards.Items.Count);

            filter.SelectedIndex = 4;
            cards.SelectedIndex = 0;
            var originalState = Store.GetReviewState(data.Cards[3].Id);
            var changes = 0;
            window.CardsChanged += (_, _) => changes++;
            RunModal(window,
                () => Control<Button>(window, "EditCardButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),
                editor =>
                {
                    var levels = Control<ComboBox>(editor, "ReviewLevelComboBox");
                    Assert.AreEqual(3, levels.SelectedIndex);
                    CollectionAssert.AreEqual(new[] { "0", "1", "2", "3", "4", "5" },
                        levels.Items.Cast<string>().ToArray());
                    levels.Text = "8";
                    Control<TextBox>(editor, "AnswerTextBox").Text = "Updated with level";
                    Control<Button>(editor, "SaveCardButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                });
            Assert.AreEqual(1, changes);
            Assert.AreEqual(originalState! with { Level = 8 }, Store.GetReviewState(data.Cards[3].Id));
            Assert.AreEqual("Updated with level",
                Store.GetCards(data.Package.Id).Single(card => card.Id == data.Cards[3].Id).Answer);
            Assert.AreEqual(0, cards.Items.Count, "A card moved to another level must leave the active filter.");
            Assert.IsFalse(Control<Button>(window, "EditCardButton").IsEnabled);
            filter.SelectedIndex = 6;
            Assert.AreEqual(3, cards.Items.Count);
            filter.SelectedIndex = 0;
            Assert.AreEqual(7, cards.Items.Count);

            cards.SelectedIndex = 0;
            RunModal(window,
                () => Control<Button>(window, "EditCardButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),
                editor =>
                {
                    Control<ComboBox>(editor, "ReviewLevelComboBox").SelectedIndex = 4;
                    editor.Close();
                });
            Assert.AreEqual(0, Store.GetReviewState(data.Cards[0].Id)!.Level);
            Assert.AreEqual(1, changes);
        }
        finally
        {
            window?.Close();
        }
    }

    private static void VerifyStackedLevelStatistics(MainWindow main)
    {
        var startPicker = Control<DatePicker>(main, "StatisticsStartDatePicker");
        var endPicker = Control<DatePicker>(main, "StatisticsEndDatePicker");
        var previousStart = startPicker.SelectedDate;
        var previousEnd = endPicker.SelectedDate;
        try
        {
            endPicker.SelectedDate = new DateTime(2026, 11, 3);
            startPicker.SelectedDate = new DateTime(2026, 10, 19);
            var chart = Control<StatisticsTimelineLineChart>(main, "StatisticsLevelTimelineLineChart");
            Assert.IsNotNull(chart.LevelPeriods);
            Assert.HasCount(16, chart.LevelPeriods);
            Assert.AreEqual(3, chart.LevelPeriods[^1].Distribution.Total);
            Assert.AreEqual(3, chart.LevelPeriods[^1].Distribution.Unseen);
            Assert.AreEqual(Visibility.Visible,
                Control<FrameworkElement>(main, "StatisticsLevelTimelineChart").Visibility);
            Assert.HasCount(7, Control<ItemsControl>(main, "StatisticsLevelTimelineLegend").Items);
            startPicker.SelectedDate = new DateTime(2026, 11, 4);
            Assert.IsNull(chart.LevelPeriods, "Invalid dates must clear the level chart as well.");
        }
        finally
        {
            startPicker.SelectedDate = previousStart;
            endPicker.SelectedDate = previousEnd;
        }
    }

    private void VerifyReviewLevelPreviews(string packageId)
    {
        var languageBefore = UiResources.CurrentLanguage;
        var expectedLevels = new[]
        {
            new[] { 0, 0, 1, 2 }, new[] { 0, 1, 2, 3 }, new[] { 0, 2, 3, 4 },
            new[] { 0, 3, 4, 5 }, new[] { 0, 4, 5, 6 }, new[] { 0, 5, 6, 7 },
            new[] { 0, 6, 7, 8 }
        };
        var names = new[] { "Again", "Hard", "Good", "Easy" };
        var card = Store.CreateCard(packageId, new CardContent("Preview", "Answer", null, null, []),
            DateTimeOffset.UtcNow);
        try
        {
            foreach (var language in new[] { "fr", "en" })
            {
                UiResources.SetLanguage(language);
                for (var level = 0; level <= 6; level++)
                {
                    ExecuteSql("UPDATE card_review_state SET level = $level WHERE card_id = $id;",
                        ("$level", level), ("$id", card.Id));
                    var stateBefore = Store.GetReviewState(card.Id);
                    var prompt = new ReviewPromptWindow(card, Store);
                    try
                    {
                        prompt.Show();
                        prompt.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                        Assert.IsTrue(prompt.HasReviewEvent);
                        var panel = Control<FrameworkElement>(prompt, "ReviewActionsPanel");
                        Assert.AreEqual(Visibility.Collapsed, panel.Visibility);
                        Control<Button>(prompt, "RevealAnswerButton")
                            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        prompt.UpdateLayout();
                        Assert.IsTrue(panel.IsVisible);

                        for (var index = 0; index < names.Length; index++)
                        {
                            var label = Control<TextBlock>(prompt, names[index] + "LevelTextBlock");
                            var button = Control<Button>(prompt, names[index] + "Button");
                            var prefix = language == "fr" ? "Niv." : "Lvl.";
                            Assert.AreEqual($"{prefix} {level} → {expectedLevels[level][index]}", label.Text);
                            Assert.IsTrue(label.IsVisible);
                            Assert.IsGreaterThanOrEqualTo(
                                button.TranslatePoint(new Point(0, button.ActualHeight), prompt).Y,
                                label.TranslatePoint(new Point(0, 0), prompt).Y);
                        }

                        Assert.AreEqual(stateBefore, Store.GetReviewState(card.Id),
                            "Previewing the levels must not change the stored review state.");
                    }
                    finally
                    {
                        prompt.CloseIfOpen();
                    }
                }
            }
        }
        finally
        {
            UiResources.SetLanguage(languageBefore);
            Store.DeleteCard(packageId, card.Id);
        }
    }

    private void VerifyCompanionMovement_RefreshesMonitorBeforePlacingQuestion(CardRecord card)
    {
        var companion = new CompanionWindow(null, null, null);
        var prompt = new ReviewPromptWindow(card, Store);
        try
        {
            companion.Show();
            var monitor = ScreenMonitors.FromPoint(
                companion,
                new ScreenPoint(companion.Bounds.Left + companion.Width / 2,
                    companion.Bounds.Top + companion.Height / 2));
            var workArea = monitor.WorkArea;
            companion.Left = workArea.Left + 100;
            companion.Top = workArea.Top + 100;
            var monitorField = typeof(CompanionWindow).GetField(
                "_currentMonitor",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(monitorField);
            ScreenRect? notifiedWorkArea = null;
            companion.BoundsChanged += () =>
            {
                notifiedWorkArea = companion.WorkArea;
                prompt.PlaceNextTo(companion.Bounds, companion.WorkArea);
            };

            // Simulate a cached previous screen on either side, without requiring two physical monitors.
            foreach (var offset in new[] { -workArea.Width * 2, workArea.Width * 2 })
            {
                monitorField.SetValue(companion, new MonitorWorkArea(
                    "PreviousMonitor",
                    workArea with { Left = workArea.Left + offset },
                    IsPrimary: false));
                notifiedWorkArea = null;

                companion.Left += 10;

                Assert.AreEqual<ScreenRect?>(workArea, notifiedWorkArea,
                    "Movement must publish the destination work area before the question is placed.");
                Assert.IsGreaterThanOrEqualTo(workArea.Left, prompt.Left);
                Assert.IsLessThanOrEqualTo(workArea.Right, prompt.Left + prompt.Width);
                Assert.IsGreaterThanOrEqualTo(workArea.Top, prompt.Top);
            }
        }
        finally
        {
            prompt.CloseIfOpen();
            companion.CloseForShutdown();
        }
    }

    private static void VerifyReviewInvitationActions()
    {
        var invitation = new ReviewInvitationWindow(5, "Reporter 5 min");
        try
        {
            invitation.PlaceNextTo(
                new ScreenRect(300, 300, 100, 100),
                new ScreenRect(0, 0, 1000, 800));
            invitation.Show();
            invitation.UpdateLayout();
            Assert.AreEqual(452, invitation.Width);
            Assert.AreEqual(SizeToContent.Height, invitation.SizeToContent);
            var content = Control<StackPanel>(invitation, "InvitationContent");
            Assert.AreEqual(content.ActualHeight + 26, invitation.ActualHeight, 1.5);
            var tailLeft = Control<System.Windows.Shapes.Path>(invitation, "TailLeft");
            var tailRight = Control<System.Windows.Shapes.Path>(invitation, "TailRight");
            Assert.AreEqual(Visibility.Visible, tailLeft.Visibility);
            Assert.AreEqual(Visibility.Collapsed, tailRight.Visibility);
            foreach (var companion in new[]
            {
                new ScreenRect(850, 300, 100, 100),
                new ScreenRect(0, 0, 100, 100),
                new ScreenRect(850, 700, 100, 100)
            })
            {
                invitation.PlaceNextTo(companion, new ScreenRect(0, 0, 1000, 800));
                invitation.UpdateLayout();
                var tail = tailLeft.Visibility == Visibility.Visible ? tailLeft : tailRight;
                var center = tail.TranslatePoint(new Point(0, tail.ActualHeight / 2), invitation);
                Assert.AreEqual(companion.Top + companion.Height / 2, invitation.Top + center.Y, 1);
                Assert.AreEqual(
                    companion.Left == 0 ? Visibility.Visible : Visibility.Collapsed,
                    tailLeft.Visibility);
            }
            var buttons = VisualDescendants(invitation).OfType<Button>().ToArray();
            Assert.HasCount(2, buttons);
            CollectionAssert.AreEqual(
                new[] { "ShowButton", "SnoozeButton" },
                buttons.Select(button => button.Name).ToArray());
            var showButton = Control<Button>(invitation, "ShowButton");
            var snoozeButton = Control<Button>(invitation, "SnoozeButton");
            Assert.AreSame(Application.Current.FindResource("ReviewRevealButtonStyle"), showButton.Style);
            Assert.AreSame(Application.Current.FindResource("SecondarySmallButtonStyle"), snoozeButton.Style);
            Assert.AreEqual(120, snoozeButton.MinWidth);
            Assert.AreEqual(showButton.ActualWidth, snoozeButton.ActualWidth * 2, 1);
            var invitationText = Control<TextBlock>(invitation, "InvitationText");
            var actions = Control<Grid>(invitation, "ReviewInvitationActions");
            Assert.AreEqual(actions.ActualWidth, invitationText.ActualWidth, 0.5);
            Assert.AreEqual(
                showButton.TranslatePoint(new Point(), invitation).Y,
                snoozeButton.TranslatePoint(new Point(), invitation).Y,
                0.5);
            Assert.IsGreaterThan(
                showButton.TranslatePoint(new Point(), invitation).X,
                snoozeButton.TranslatePoint(new Point(), invitation).X);
            var originalHeight = invitation.ActualHeight;
            invitationText.Text = new string('A', 100);
            invitation.UpdateLayout();
            Assert.AreEqual(TextWrapping.Wrap, invitationText.TextWrapping);
            Assert.IsGreaterThan(20, invitationText.ActualHeight);
            Assert.IsGreaterThan(originalHeight, invitation.ActualHeight);
            Assert.AreEqual(content.ActualHeight + 26, invitation.ActualHeight, 1.5);
            Assert.IsFalse(
                VisualDescendants(invitation).OfType<TextBlock>()
                    .Any(textBlock => textBlock.Text is "Choisissez une action." or "Choose an action."),
                "The invitation should not show the removed action prompt.");
            Assert.AreEqual(UiText.Get("ShowReviewInvitation", "fr"),
                Control<Button>(invitation, "ShowButton").Content);
            Assert.AreEqual("Reporter 5 min", Control<Button>(invitation, "SnoozeButton").Content);

            var showRequested = false;
            var snoozed = false;
            invitation.ShowRequested += (_, _) => showRequested = true;
            invitation.Snoozed += (_, _) => snoozed = true;
            foreach (var button in buttons)
            {
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }

            Assert.IsTrue(showRequested);
            Assert.IsTrue(snoozed);
            Assert.AreEqual(5, invitation.SnoozeMinutes);
        }
        finally
        {
            invitation.Close();
        }
    }

    private void VerifyDailyScheduleSettings(MainWindow main)
    {
        Control<Button>(main, "NavigationSettingsButton")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Control<RadioButton>(main, "SettingsReviewsTab").IsChecked = true;
        Assert.IsTrue(Control<RadioButton>(main, "IntervalRadioButton").IsChecked);
        var initialSettings = Store.GetSettings();
        var questionsPerSeries = Control<TextBox>(main, "QuestionsPerSeriesTextBox");
        var intervalMinutes = Control<TextBox>(main, "IntervalMinutesTextBox");
        foreach (var control in new Control[]
        {
            questionsPerSeries, intervalMinutes,
            Control<Button>(main, "NavigationSettingsButton"),
            Control<RadioButton>(main, "SettingsReviewsTab"),
            Control<ToggleButton>(main, "PauseDuringTeamsMeetingsToggle"),
            Control<ComboBox>(main, "UiLanguageComboBox"),
            Control<Slider>(main, "AvatarSizeSlider")
        })
        {
            Assert.IsNull(control.FocusVisualStyle, "Shared controls do not draw focus adorners.");
            Assert.IsTrue(control.Focusable, "Removing the visual indicator must preserve keyboard focus.");
        }
        questionsPerSeries.ApplyTemplate();
        Assert.IsNull(questionsPerSeries.Template.FindName("FocusRing", questionsPerSeries));
        var fieldBorder = Assert.IsInstanceOfType<Border>(
            questionsPerSeries.Template.FindName("Chrome", questionsPerSeries));
        var unfocusedBorderBrush = fieldBorder.BorderBrush;
        main.Show();
        main.UpdateLayout();
        main.Activate();
        Assert.IsTrue(questionsPerSeries.Focus());
        Assert.AreSame(unfocusedBorderBrush, fieldBorder.BorderBrush,
            "Focusing a field does not add a blue border.");
        foreach (var name in new[]
        {
            "SaveReviewSettingsButton", "CancelReviewSettingsButton",
            "SaveInvitationSettingsButton", "CancelInvitationSettingsButton"
        })
        {
            Assert.IsNull(main.FindName(name));
        }
        questionsPerSeries.Text = "0";
        intervalMinutes.Text = "20";
        Assert.AreEqual(initialSettings.IntervalSeconds, Store.GetSettings().IntervalSeconds,
            "Typing alone does not save settings.");
        questionsPerSeries.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
        Assert.AreEqual(Visibility.Visible,
            Control<TextBlock>(main, "ReviewScheduleValidationText").Visibility);
        Assert.AreEqual(initialSettings.IntervalSeconds, Store.GetSettings().IntervalSeconds);
        Assert.AreEqual(initialSettings.QuestionsPerSeries, Store.GetSettings().QuestionsPerSeries);
        Assert.AreEqual(initialSettings.UseFixedSchedule, Store.GetSettings().UseFixedSchedule);
        Assert.AreEqual("0", questionsPerSeries.Text);

        questionsPerSeries.Text = "7";
        intervalMinutes.Text = "20";
        Assert.IsTrue(intervalMinutes.Focus(), "Keyboard focus remains available to save on field exit.");
        Assert.AreEqual(Visibility.Collapsed,
            Control<TextBlock>(main, "ReviewScheduleValidationText").Visibility);
        Assert.AreEqual(7L, Store.GetSettings().QuestionsPerSeries);
        Assert.AreEqual(1200, Store.GetSettings().IntervalSeconds);
        questionsPerSeries.Text = "0";

        var snoozeMinutes = Control<TextBox>(main, "ReviewSnoozeMinutesTextBox");
        snoozeMinutes.Text = "0";
        snoozeMinutes.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
        Assert.AreEqual(initialSettings.ReviewSnoozeMinutes, Store.GetSettings().ReviewSnoozeMinutes);
        Assert.AreEqual("0", snoozeMinutes.Text);
        Assert.AreEqual(Visibility.Visible,
            Control<TextBlock>(main, "InvitationSettingsValidationText").Visibility);
        snoozeMinutes.Text = "10";
        Assert.AreEqual(initialSettings.ReviewSnoozeMinutes, Store.GetSettings().ReviewSnoozeMinutes);
        snoozeMinutes.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
        Assert.AreEqual(10, Store.GetSettings().ReviewSnoozeMinutes);
        Assert.AreEqual("0", questionsPerSeries.Text,
            "Saving invitation settings preserves invalid cadence input.");
        Assert.AreEqual("10", snoozeMinutes.Text);
        questionsPerSeries.Text = "7";

        var fixedMode = Control<RadioButton>(main, "FixedScheduleRadioButton");
        fixedMode.IsChecked = true;
        Assert.AreEqual(Visibility.Collapsed, Control<StackPanel>(main, "IntervalSettingsPanel").Visibility);
        Assert.AreEqual(Visibility.Visible, Control<StackPanel>(main, "FixedSchedulePanel").Visibility);
        var add = Control<Button>(main, "AddScheduleSlotButton");
        var items = Control<ItemsControl>(main, "DailyScheduleItems");
        add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        main.UpdateLayout();
        Assert.HasCount(2, items.Items);
        var textBoxes = VisualDescendants(items).OfType<TextBox>().ToArray();
        Assert.HasCount(4, textBoxes);
        textBoxes[0].Text = "14:30";
        textBoxes[1].Text = "5";
        textBoxes[2].Text = "09:00";
        textBoxes[3].Text = "0";
        textBoxes[3].RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
        Assert.AreEqual(Visibility.Visible,
            Control<TextBlock>(main, "ReviewScheduleValidationText").Visibility);
        Assert.AreEqual(7L, Store.GetSettings().QuestionsPerSeries);
        Assert.AreEqual(1200, Store.GetSettings().IntervalSeconds);
        Assert.AreEqual("0", textBoxes[3].Text);
        textBoxes[3].Text = "3";
        textBoxes[3].RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
        var settings = Store.GetSettings();
        Assert.IsTrue(settings.UseFixedSchedule);
        CollectionAssert.AreEqual(
            new[] { new DailyReviewSlot(new TimeOnly(9, 0), 3), new DailyReviewSlot(new TimeOnly(14, 30), 5) },
            settings.DailyReviewSlots!.ToArray());
        Assert.AreEqual(1200, settings.IntervalSeconds);
        Assert.AreEqual(7L, settings.QuestionsPerSeries);
        main.UpdateLayout();
        CollectionAssert.AreEqual(textBoxes,
            VisualDescendants(items).OfType<TextBox>().ToArray(),
            "Saving preserves the input controls and their focus.");
        textBoxes[2].Text = "14:30";
        textBoxes[2].RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
        Assert.AreEqual(Visibility.Visible,
            Control<TextBlock>(main, "ReviewScheduleValidationText").Visibility);
        CollectionAssert.AreEqual(settings.DailyReviewSlots!.ToArray(),
            Store.GetSettings().DailyReviewSlots!.ToArray(), "Duplicate times are not saved.");
        textBoxes[2].Text = "09:00";
        textBoxes[2].RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));

        Control<RadioButton>(main, "IntervalRadioButton").IsChecked = true;
        Assert.IsFalse(Store.GetSettings().UseFixedSchedule);
        Assert.AreEqual("7", Control<TextBox>(main, "QuestionsPerSeriesTextBox").Text);
        Assert.AreEqual("20", Control<TextBox>(main, "IntervalMinutesTextBox").Text);
        fixedMode.IsChecked = true;
        main.UpdateLayout();
        var remove = VisualDescendants(items).OfType<Button>()
            .Last(button => button.Name == "RemoveScheduleSlotButton");
        remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        CollectionAssert.AreEqual(
            new[] { new DailyReviewSlot(new TimeOnly(14, 30), 5) },
            Store.GetSettings().DailyReviewSlots!.ToArray());
        main.UpdateLayout();
        VisualDescendants(items).OfType<Button>()
            .Single(button => button.Name == "RemoveScheduleSlotButton")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.AreEqual(Visibility.Visible,
            Control<TextBlock>(main, "ReviewScheduleValidationText").Visibility);
        Assert.HasCount(1, Store.GetSettings().DailyReviewSlots!,
            "Removing the last slot leaves the saved schedule intact.");
        Control<RadioButton>(main, "IntervalRadioButton").IsChecked = true;
        Assert.IsFalse(Store.GetSettings().UseFixedSchedule);
    }

    private static T Control<T>(Window window, string name) where T : FrameworkElement =>
        window.FindName(name) as T
        ?? (window.FindName("CardContent") as CardContentView)?.FindName(name) as T
        ?? throw new AssertFailedException($"Missing {typeof(T).Name}: {name}.");

    private static byte[] CreatePngImage(int width = 1, int height = 1)
    {
        var pixels = new byte[width * height * 4];
        for (var index = 3; index < pixels.Length; index += 4)
        {
            pixels[index] = 0xFF;
        }

        var bitmap = BitmapSource.Create(
            width,
            height,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            pixels,
            width * 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static T RowControl<T>(ListBox list, int index, string name) where T : FrameworkElement
    {
        list.UpdateLayout();
        var item = list.ItemContainerGenerator.ContainerFromIndex(index) as ListBoxItem;
        if (item is null)
        {
            // Containers may not be realized yet (virtualization or pending layout on slower CI agents).
            list.ScrollIntoView(list.Items[index]);
            list.Dispatcher.Invoke(DispatcherPriority.Loaded, new Action(() => { }));
            list.UpdateLayout();
            item = list.ItemContainerGenerator.ContainerFromIndex(index) as ListBoxItem;
        }

        if (item is null)
        {
            throw new AssertFailedException($"Row container {index} was not generated.");
        }

        var presenter = VisualDescendants(item).OfType<ContentPresenter>().First();
        return presenter.ContentTemplate.FindName(name, presenter) as T
            ?? throw new AssertFailedException($"Missing row control: {name}.");
    }

    private static IEnumerable<DependencyObject> VisualDescendants(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (var descendant in VisualDescendants(child))
            {
                yield return descendant;
            }
        }
    }

    private static void RunModal(Window owner, Action open, Action<Window> interact)
    {
        ExceptionDispatchInfo? failure = null;
        owner.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            var child = owner.OwnedWindows.Cast<Window>().Single();
            try
            {
                interact(child);
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
            finally
            {
                if (child.IsVisible)
                {
                    child.Close();
                }
            }
        }));
        open();
        failure?.Throw();
    }
}
