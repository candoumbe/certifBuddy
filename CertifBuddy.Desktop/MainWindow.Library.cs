using System.Windows;
using System.Windows.Controls;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private PackageLibrary _packageLibrary = new(PackageLibrary.DefaultPackageDirectory);
    private IReadOnlyList<LibraryPackage>? _libraryPackages;
    private LibraryListItem[] _libraryItems = [];
    private string? _libraryLoadError;
    private bool _isLoadingLibrary;

    /// <summary>Gets whether the library catalog is being read in the background.</summary>
    internal bool IsLoadingLibrary => _isLoadingLibrary;

    /// <summary>Replaces the bundled library, for tests that need a controlled catalog.</summary>
    internal void UseLibrary(PackageLibrary packageLibrary)
    {
        _packageLibrary = packageLibrary ?? throw new ArgumentNullException(nameof(packageLibrary));
        _libraryPackages = null;
        _libraryLoadError = null;
        _libraryItems = [];
        _isLoadingLibrary = false;
        RefreshVisibleLibraryItems();
    }

    // The bundled catalog holds thousands of cards: it is parsed once, off the UI thread,
    // the first time the library page is opened.
    private void EnsureLibraryLoaded()
    {
        if (_libraryPackages is not null)
        {
            RefreshLibraryList();
            return;
        }

        if (_isLoadingLibrary)
        {
            return;
        }

        _isLoadingLibrary = true;
        _libraryLoadError = null;
        RefreshVisibleLibraryItems(Text("LibraryLoading"));
        var library = _packageLibrary;
        Task.Run(library.Load).ContinueWith(
            task => Dispatcher.BeginInvoke(() => CompleteLibraryLoad(library, task)),
            TaskScheduler.Default);
    }

    private void CompleteLibraryLoad(PackageLibrary library, Task<IReadOnlyList<LibraryPackage>> loadTask)
    {
        if (_isClosed || !ReferenceEquals(library, _packageLibrary))
        {
            return;
        }

        _isLoadingLibrary = false;
        if (loadTask.Exception?.GetBaseException() is { } exception)
        {
            _libraryLoadError = exception is PackageImportException
                ? UiText.TranslateImportError(exception.Message, _uiLanguage)
                : exception.Message;
            RefreshLibraryList();
            return;
        }

        _libraryPackages = loadTask.Result;
        try
        {
            // Packages seeded by earlier versions are the library packages themselves.
            if (_localStore.LinkLibraryPackagesByName(_libraryPackages
                    .Select(entry => (entry.Id, entry.Title))
                    .ToArray()) > 0)
            {
                RefreshPackageList();
                return;
            }
        }
        catch (LocalStorageException)
        {
            // Reported by RefreshLibraryList, which disables downloads while storage is unavailable.
        }

        RefreshLibraryList();
    }

    private void RefreshLibraryList()
    {
        if (_libraryPackages is null)
        {
            _libraryItems = [];
            RefreshVisibleLibraryItems();
            return;
        }

        IReadOnlyDictionary<string, string>? links;
        try
        {
            links = _localStore.GetLibraryPackageLinks();
        }
        catch (LocalStorageException)
        {
            // The packages page already reports storage failures; downloads stay disabled meanwhile.
            links = null;
        }

        _libraryItems = _libraryPackages
            .Select(entry =>
            {
                var isDownloaded = links?.ContainsKey(entry.Id) == true;
                return new LibraryListItem(
                    entry,
                    links is not null && !isDownloaded,
                    isDownloaded ? Text("LibraryDownloaded") : string.Empty,
                    Text(isDownloaded ? "LibraryDownloaded" : "LibraryDownload"),
                    isDownloaded ? "\uE73E" : "\uE896",
                    UiText.Format(
                        isDownloaded ? "LibraryDownloadedOf" : "LibraryDownloadOf",
                        _uiLanguage,
                        entry.Title),
                    UiText.Format("LibraryViewCardsOf", _uiLanguage, entry.Title));
            })
            .ToArray();
        RefreshVisibleLibraryItems(links is null ? Text("PackageListNotLoaded") : null);
    }

    private void RefreshVisibleLibraryItems(string? statusOverride = null)
    {
        var selectedId = (LibraryList.SelectedItem as LibraryListItem)?.Entry.Id;
        var query = LibrarySearchTextBox.Text.Trim();
        var visibleItems = _libraryItems
            .Where(item => item.Entry.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .ToArray();
        LibraryList.ItemsSource = visibleItems;
        LibraryList.SelectedItem = visibleItems.FirstOrDefault(item => item.Entry.Id == selectedId);
        LibraryPackagesHeading.Text = _libraryPackages is null
            ? Text("LibraryPackagesHeading")
            : $"{Text("LibraryPackagesHeading")} ({_libraryItems.Length})";
        LibraryStatusText.Text = statusOverride ?? GetLibraryStatus(visibleItems.Length);
    }

    private string GetLibraryStatus(int visibleItemCount)
    {
        if (_isLoadingLibrary)
        {
            return Text("LibraryLoading");
        }

        if (_libraryLoadError is not null)
        {
            return UiText.Format("LibraryLoadFailed", _uiLanguage, _libraryLoadError);
        }

        if (_libraryPackages is null)
        {
            return string.Empty;
        }

        return _libraryItems.Length == 0
            ? Text("LibraryEmpty")
            : visibleItemCount == 0 ? Text("LibraryNoMatch") : string.Empty;
    }

    private void LibrarySearchTextBox_TextChanged(object sender, TextChangedEventArgs e) =>
        RefreshVisibleLibraryItems();

    private void ViewLibraryCards_Click(object sender, RoutedEventArgs e)
    {
        if (LibraryItemFromAction(sender) is not { } item)
        {
            return;
        }

        new LibraryCardsWindow(item.Entry) { Owner = this }.ShowDialog();
    }

    private void DownloadLibraryPackage_Click(object sender, RoutedEventArgs e)
    {
        if (LibraryItemFromAction(sender) is not { CanDownload: true } item)
        {
            return;
        }

        try
        {
            var package = PackageLibrary.Download(_localStore, item.Entry, DateTimeOffset.UtcNow);
            RefreshPackageList(package.Id);
            RefreshVisibleLibraryItems(
                UiText.Format("LibraryDownloadCompleted", _uiLanguage, package.Name));
        }
        catch (LocalStorageException exception)
        {
            StorageErrorDialog.Show(this, "PackageSaveFailed", exception);
            RefreshLibraryList();
        }
    }

    private static LibraryListItem? LibraryItemFromAction(object sender) =>
        (sender as FrameworkElement)?.DataContext as LibraryListItem;

    private sealed record LibraryListItem(
        LibraryPackage Entry,
        bool CanDownload,
        string DownloadedLabel,
        string DownloadLabel,
        string DownloadGlyph,
        string DownloadAccessibleName,
        string ViewCardsAccessibleName);
}
