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
        File.WriteAllBytes(Path.Combine(libraryDirectory, "01-template.bdeck"),
            BdeckSerializer.Write(LegacyDeckConverter.Convert(System.Text.Encoding.UTF8.GetBytes(template))));
        File.WriteAllBytes(Path.Combine(libraryDirectory, "02-legacy.bdeck"),
            BdeckSerializer.Write(LegacyDeckConverter.Convert(System.Text.Encoding.UTF8.GetBytes(
                template.Replace("Mon paquet de révision", "Réseaux", StringComparison.Ordinal)))));
        Store.SaveSettings(Store.GetSettings() with { UiLanguage = "fr", AssistantEnabled = false });
        var packageCountBefore = Store.GetPackages().Count;
        MainWindow? main = null;
        try
        {
            main = new MainWindow(new AssistantSession(), Store, () => false);
            main.UseLibrary(new PackageLibrary(libraryDirectory));
            main.Show();
            Assert.IsNull(main.FindName("NavigationLibraryButton"));
            Control<Button>(main, "NavigationPackagesButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var openLibrary = Control<Button>(main, "OpenLibraryButton");
            Assert.IsTrue(openLibrary.IsVisible);
            Assert.AreEqual("Bibliothèque",
                AutomationProperties.GetName(openLibrary));
            string? downloadedId = null;
            RunModal(main, () => openLibrary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)), child =>
            {
                var libraryWindow = Assert.IsInstanceOfType<LibraryWindow>(child);
                Assert.AreSame(main, libraryWindow.Owner);
                Assert.AreEqual(Visibility.Visible, Control<FrameworkElement>(main, "PackagesPageContent").Visibility);
                PumpUntil(() => !libraryWindow.IsLoadingLibrary);
                var library = Control<ListBox>(libraryWindow, "LibraryList");
                Assert.AreEqual(2, library.Items.Count);
                Assert.AreEqual("Certifications disponibles (2)", Control<TextBlock>(libraryWindow, "LibraryPackagesHeading").Text);
                Assert.AreEqual(string.Empty, Control<TextBlock>(libraryWindow, "LibraryStatusText").Text);
                Assert.HasCount(packageCountBefore, Store.GetPackages());

                var templateDownload = RowControl<Button>(library, 0, "LibraryDownloadButton");
                var legacyDownload = RowControl<Button>(library, 1, "LibraryDownloadButton");
                Assert.IsTrue(templateDownload.IsEnabled);
                Assert.AreEqual("Télécharger Mon paquet de révision dans Paquets & questions",
                    AutomationProperties.GetName(templateDownload));
                Assert.IsTrue(legacyDownload.IsEnabled);
                Assert.AreEqual("Télécharger Réseaux dans Paquets & questions",
                    AutomationProperties.GetName(legacyDownload));
                Assert.IsFalse(Store.GetLibraryPackageLinks().ContainsKey("02-legacy"));

                RunModal(libraryWindow,
                    () => RowControl<Button>(library, 0, "LibraryViewCardsButton")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),
                    preview =>
                    {
                        var viewer = Assert.IsInstanceOfType<LibraryCardsWindow>(preview);
                        Assert.AreEqual("Mon paquet de révision", Control<TextBlock>(viewer, "PackageTitleText").Text);
                        Assert.AreEqual("3 cartes", Control<TextBlock>(viewer, "CardCountText").Text);
                        var cards = Control<ListView>(viewer, "CardsList");
                        Assert.AreEqual(3, cards.Items.Count);
                        Assert.IsEmpty(VisualDescendants(viewer).OfType<TextBox>());
                    });
                Assert.HasCount(packageCountBefore, Store.GetPackages());

                templateDownload.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                downloadedId = Store.GetLibraryPackageLinks()["01-template"];
                var downloaded = Store.GetPackage(downloadedId)!;
                Assert.AreEqual("Mon paquet de révision", downloaded.Name);
                Assert.HasCount(3, Store.GetCards(downloadedId));
                Assert.AreEqual("« Mon paquet de révision » a été ajouté à Paquets & questions.",
                    Control<TextBlock>(libraryWindow, "LibraryStatusText").Text);
                Assert.IsFalse(RowControl<Button>(library, 0, "LibraryDownloadButton").IsEnabled);
                Assert.IsTrue(Control<ListBox>(main, "PackagesList").Items.Cast<object>()
                    .Any(item => GetPackageId(item) == downloadedId));
            });

            Assert.IsNotNull(downloadedId);
            Assert.IsTrue(Store.DeletePackage(downloadedId));
            RunModal(main, () => openLibrary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)), child =>
            {
                var libraryWindow = Assert.IsInstanceOfType<LibraryWindow>(child);
                PumpUntil(() => !libraryWindow.IsLoadingLibrary);
                var library = Control<ListBox>(libraryWindow, "LibraryList");
                Assert.IsTrue(RowControl<Button>(library, 0, "LibraryDownloadButton").IsEnabled);

                var search = Control<TextBox>(libraryWindow, "LibrarySearchTextBox");
                search.Text = "réseaux";
                Assert.AreEqual(1, library.Items.Count);
                search.Text = "introuvable";
                Assert.AreEqual(0, library.Items.Count);
                Assert.AreEqual("Aucune certification ne correspond à la recherche.",
                    Control<TextBlock>(libraryWindow, "LibraryStatusText").Text);
                search.Clear();
                Control<Button>(libraryWindow, "CloseLibraryButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.IsFalse(libraryWindow.IsVisible);
            });

            var imported = new PackageImportFileReader().Read(Path.Combine(libraryDirectory, "01-template.bdeck"));
            Store.ApplyDeckImport(imported.CreateRecords("Import renommé hors bibliothèque", DateTimeOffset.UtcNow));
            RunModal(main, () => openLibrary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)), child =>
            {
                var libraryWindow = Assert.IsInstanceOfType<LibraryWindow>(child);
                PumpUntil(() => !libraryWindow.IsLoadingLibrary);
                var library = Control<ListBox>(libraryWindow, "LibraryList");
                Assert.IsFalse(RowControl<Button>(library, 0, "LibraryDownloadButton").IsEnabled);
                Assert.IsTrue(RowControl<Button>(library, 1, "LibraryDownloadButton").IsEnabled);
                Assert.IsEmpty(Store.GetLibraryPackageLinks(), "Identity recognition must not create heuristic links.");
            });

            main.UseLibrary(new PackageLibrary(Path.Combine(TestDirectory, "missing-library")));
            RunModal(main, () => openLibrary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)), child =>
            {
                var libraryWindow = Assert.IsInstanceOfType<LibraryWindow>(child);
                PumpUntil(() => !libraryWindow.IsLoadingLibrary);
                Assert.AreEqual(0, Control<ListBox>(libraryWindow, "LibraryList").Items.Count);
                StringAssert.StartsWith(Control<TextBlock>(libraryWindow, "LibraryStatusText").Text,
                    "La bibliothèque n’a pas pu être chargée : ");
            });
        }
        finally
        {
            main?.Close();
        }
    }
}
