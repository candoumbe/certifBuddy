using System.Windows;
using System.Windows.Controls;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class LibraryWindow : Window
{
    private readonly LocalStore _localStore;
    private readonly string _uiLanguage;
    private bool _isClosed;
    private readonly Task<IReadOnlyList<LibraryPackage>> _libraryLoadTask;
    private IReadOnlyList<LibraryPackage>? _libraryPackages;
    private LibraryListItem[] _libraryItems = [];
    private string? _libraryLoadError;
    private bool _isLoadingLibrary;

    internal LibraryWindow(LocalStore localStore, Task<IReadOnlyList<LibraryPackage>> libraryLoadTask)
    {
        _localStore = localStore ?? throw new ArgumentNullException(nameof(localStore));
        _libraryLoadTask = libraryLoadTask ?? throw new ArgumentNullException(nameof(libraryLoadTask));
        _uiLanguage = UiResources.CurrentLanguage;
        InitializeComponent();
        Loaded += (_, _) => EnsureLibraryLoaded();
        Closed += (_, _) => _isClosed = true;
    }

    internal event Action<string?>? PackagesChanged;

    private string Text(string key) => UiText.Get(key, _uiLanguage);

    /// <summary>Gets whether the library catalog is being read in the background.</summary>
    internal bool IsLoadingLibrary => _isLoadingLibrary;

    // The bundled catalog holds thousands of cards: it is parsed once, off the UI thread,
    // when the library window is opened.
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
        _libraryLoadTask.ContinueWith(
            task => Dispatcher.BeginInvoke(() => CompleteLibraryLoad(task)),
            TaskScheduler.Default);
    }

    private void CompleteLibraryLoad(Task<IReadOnlyList<LibraryPackage>> loadTask)
    {
        if (_isClosed)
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
                PackagesChanged?.Invoke(null);
                RefreshLibraryList();
                return;
            }
        }
        catch (LocalStorageException storageException)
        {
            StorageErrorDialog.Show(this, "PackageListNotLoaded", storageException);
            _libraryItems = [];
            RefreshVisibleLibraryItems(Text("PackageListNotLoaded"));
            return;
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
        catch (LocalStorageException exception)
        {
            StorageErrorDialog.Show(this, "PackageListNotLoaded", exception);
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
            PackagesChanged?.Invoke(package.Id);
            RefreshLibraryList();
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

    private void CloseLibrary_Click(object sender, RoutedEventArgs e) => Close();

    private sealed record LibraryListItem(
        LibraryPackage Entry,
        bool CanDownload,
        string DownloadedLabel,
        string DownloadLabel,
        string DownloadGlyph,
        string DownloadAccessibleName,
        string ViewCardsAccessibleName);
}
