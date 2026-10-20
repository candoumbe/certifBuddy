using System.Windows;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

internal static class StorageErrorDialog
{
    public static void Show(Window? owner, string operationKey, LocalStorageException exception)
    {
        var language = UiResources.CurrentLanguage;
        var message = LocalStorageErrorText.Format(operationKey, exception, language);
        var title = UiText.Get("StorageErrorTitle", language);
        if (owner is { IsLoaded: true })
        {
            MessageBox.Show(owner, message, title, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
