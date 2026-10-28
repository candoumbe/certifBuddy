using System.Globalization;
using System.Windows;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

internal static class UiResources
{
    public static string CurrentLanguage { get; private set; } = "fr";

    /// <summary>Gets the applied avatar preset whose specific wording overrides the default texts.</summary>
    public static string? CurrentAvatarPresetId { get; private set; }

    public static void SetLanguage(string language)
    {
        if (language is not ("fr" or "en"))
        {
            throw new ArgumentOutOfRangeException(nameof(language));
        }

        ApplyTexts(language, CurrentAvatarPresetId);
        CurrentLanguage = language;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(
            language == "en" ? "en-US" : "fr-FR");
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;
    }

    public static void SetAvatarPreset(string? avatarPresetId)
    {
        ApplyTexts(CurrentLanguage, avatarPresetId);
        CurrentAvatarPresetId = avatarPresetId;
    }

    private static void ApplyTexts(string language, string? avatarPresetId)
    {
        var application = Application.Current
            ?? throw new InvalidOperationException("The WPF application is not initialized.");
        foreach (var key in UiText.Keys)
        {
            application.Resources[key] = UiText.Get(key, language, avatarPresetId);
        }
    }
}
