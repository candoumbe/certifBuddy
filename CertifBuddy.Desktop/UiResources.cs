using System.Globalization;
using System.Windows;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

internal static class UiResources
{
    public static string CurrentLanguage { get; private set; } = "fr";

    public static void SetLanguage(string language)
    {
        if (language is not ("fr" or "en"))
        {
            throw new ArgumentOutOfRangeException(nameof(language));
        }

        var application = Application.Current
            ?? throw new InvalidOperationException("The WPF application is not initialized.");
        foreach (var key in UiText.Keys)
        {
            application.Resources[key] = UiText.Get(key, language);
        }

        CurrentLanguage = language;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(
            language == "en" ? "en-US" : "fr-FR");
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;
    }
}
