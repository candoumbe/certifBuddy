using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using CertifBuddy.Core;
using CertifBuddy.Desktop;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Tests;

public sealed partial class PackageQuestionsWindowTests
{
    private void VerifyLibrary_ViewsCardsDownloadsPackagesAndTracksDownloadedEntries()
    {
        var libraryDirectory = Path.Combine(TestDirectory, "library");
        Directory.CreateDirectory(libraryDirectory);
        var template = PackageImportTemplate.CreateJson();
        File.WriteAllText(Path.Combine(libraryDirectory, "01-template.json"), template);
        // Same title as the packages created by CreatePackageData: stands for a package seeded by a previous version.
        File.WriteAllText(
            Path.Combine(libraryDirectory, "02-legacy.json"),
            template.Replace("Mon paquet de révision", "Réseaux", StringComparison.Ordinal));
        Store.SaveSettings(Store.GetSettings() with { UiLanguage = "fr", AssistantEnabled = false });
        var packageCountBefore = Store.GetPackages().Count;
        MainWindow? main = null;
        try
        {
            main = new MainWindow(new AssistantSession(), Store, () => false);
            main.UseLibrary(new PackageLibrary(libraryDirectory));
            main.Show();
            var navigation = Assert.IsInstanceOfType<StackPanel>(Control<Button>(main, "NavigationLibraryButton").Parent);
            Assert.AreEqual(
                navigation.Children.IndexOf(Control<Button>(main, "NavigationHomeButton")) + 1,
                navigation.Children.IndexOf(Control<Button>(main, "NavigationLibraryButton")));
            Assert.AreEqual("Bibliothèque",
                AutomationProperties.GetName(Control<Button>(main, "NavigationLibraryButton")));

            Control<Button>(main, "NavigationLibraryButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual(Visibility.Visible, Control<FrameworkElement>(main, "LibraryPageContent").Visibility);
            Assert.AreEqual(Visibility.Collapsed, Control<FrameworkElement>(main, "PackagesPageContent").Visibility);
            PumpUntil(() => !main.IsLoadingLibrary);
            var library = Control<ListBox>(main, "LibraryList");
            Assert.AreEqual(2, library.Items.Count);
            Assert.AreEqual("Certifications disponibles (2)", Control<TextBlock>(main, "LibraryPackagesHeading").Text);
            Assert.AreEqual(string.Empty, Control<TextBlock>(main, "LibraryStatusText").Text);
            Assert.HasCount(packageCountBefore, Store.GetPackages());

            var templateDownload = RowControl<Button>(library, 0, "LibraryDownloadButton");
            var legacyDownload = RowControl<Button>(library, 1, "LibraryDownloadButton");
            Assert.IsTrue(templateDownload.IsEnabled);
            Assert.AreEqual("Télécharger Mon paquet de révision dans Paquets & questions",
                AutomationProperties.GetName(templateDownload));
            Assert.IsFalse(legacyDownload.IsEnabled);
            Assert.AreEqual("Réseaux est déjà téléchargé dans Paquets & questions",
                AutomationProperties.GetName(legacyDownload));
            Assert.IsTrue(Store.GetLibraryPackageLinks().ContainsKey("02-legacy"));

            RunModal(main,
                () => RowControl<Button>(library, 0, "LibraryViewCardsButton")
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),
                child =>
                {
                    var viewer = Assert.IsInstanceOfType<LibraryCardsWindow>(child);
                    Assert.AreEqual("Mon paquet de révision", Control<TextBlock>(viewer, "PackageTitleText").Text);
                    Assert.AreEqual("3 cartes", Control<TextBlock>(viewer, "CardCountText").Text);
                    var cards = Control<ListView>(viewer, "CardsList");
                    Assert.AreEqual(3, cards.Items.Count);
                    Assert.IsEmpty(VisualDescendants(viewer).OfType<TextBox>());
                });
            Assert.HasCount(packageCountBefore, Store.GetPackages());

            templateDownload.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var downloadedId = Store.GetLibraryPackageLinks()["01-template"];
            var downloaded = Store.GetPackage(downloadedId)!;
            Assert.AreEqual("Mon paquet de révision", downloaded.Name);
            Assert.HasCount(3, Store.GetCards(downloadedId));
            Assert.AreEqual("« Mon paquet de révision » a été ajouté à Paquets & questions.",
                Control<TextBlock>(main, "LibraryStatusText").Text);
            Assert.IsFalse(RowControl<Button>(library, 0, "LibraryDownloadButton").IsEnabled);
            Assert.IsTrue(Control<ListBox>(main, "PackagesList").Items.Cast<object>()
                .Any(item => GetPackageId(item) == downloadedId));

            Assert.IsTrue(Store.DeletePackage(downloadedId));
            Control<Button>(main, "NavigationPackagesButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Control<Button>(main, "NavigationLibraryButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsTrue(RowControl<Button>(library, 0, "LibraryDownloadButton").IsEnabled);

            var search = Control<TextBox>(main, "LibrarySearchTextBox");
            search.Text = "réseaux";
            Assert.AreEqual(1, library.Items.Count);
            search.Text = "introuvable";
            Assert.AreEqual(0, library.Items.Count);
            Assert.AreEqual("Aucune certification ne correspond à la recherche.",
                Control<TextBlock>(main, "LibraryStatusText").Text);
            search.Clear();

            main.UseLibrary(new PackageLibrary(Path.Combine(TestDirectory, "missing-library")));
            Control<Button>(main, "NavigationLibraryButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PumpUntil(() => !main.IsLoadingLibrary);
            Assert.AreEqual(0, library.Items.Count);
            StringAssert.StartsWith(Control<TextBlock>(main, "LibraryStatusText").Text,
                "La bibliothèque n’a pas pu être chargée : ");
        }
        finally
        {
            main?.Close();
        }
    }
}
