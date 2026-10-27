using Microsoft.Win32;

namespace CertifBuddy.Desktop;

/// <summary>
/// Reads, without writing anything, whether Windows apps use the dark mode
/// (Settings &gt; Personalisation &gt; Colours &gt; "Choose your default app mode").
/// </summary>
internal static class SystemThemeReader
{
    private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValueName = "AppsUseLightTheme";

    public static bool AppsUseDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath, writable: false);
            return key?.GetValue(AppsUseLightThemeValueName) is int appsUseLightTheme
                && appsUseLightTheme == 0;
        }
        catch (Exception exception) when (
            exception is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
            return false;
        }
    }
}
