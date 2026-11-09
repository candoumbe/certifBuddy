using System.Windows;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private PackageLibrary _packageLibrary = new(PackageLibrary.DefaultPackageDirectory);
    private Task<IReadOnlyList<LibraryPackage>>? _libraryLoadTask;

    internal void UseLibrary(PackageLibrary packageLibrary)
    {
        _packageLibrary = packageLibrary ?? throw new ArgumentNullException(nameof(packageLibrary));
        _libraryLoadTask = null;
    }

    private void OpenLibrary_Click(object sender, RoutedEventArgs e)
    {
        _libraryLoadTask ??= Task.Run(_packageLibrary.Load);
        var library = new LibraryWindow(_localStore, _libraryLoadTask) { Owner = this };
        library.PackagesChanged += packageId => RefreshPackageList(packageId);
        library.ShowDialog();
    }
}
