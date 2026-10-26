using System.Windows;

namespace CertifBuddy.Desktop;

/// <summary>Edits a package name before it is saved by the package page.</summary>
public partial class PackageRenameWindow : Window
{
    /// <summary>Creates the name editor.</summary>
    /// <param name="packageName">The current package name.</param>
    /// <param name="uiLanguage">The interface language.</param>
    public PackageRenameWindow(string packageName, string uiLanguage)
    {
        ArgumentNullException.ThrowIfNull(packageName);
        ArgumentException.ThrowIfNullOrWhiteSpace(uiLanguage);
        InitializeComponent();
        PackageNameTextBox.Text = packageName;
        Loaded += (_, _) =>
        {
            PackageNameTextBox.Focus();
            PackageNameTextBox.SelectAll();
        };
    }

    /// <summary>Gets the trimmed name entered by the user.</summary>
    public string PackageName => PackageNameTextBox.Text.Trim();

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (PackageName.EnumerateRunes().Count() is < 1 or > 100)
        {
            ValidationMessage.Visibility = Visibility.Visible;
            PackageNameTextBox.Focus();
            return;
        }

        DialogResult = true;
    }
}
