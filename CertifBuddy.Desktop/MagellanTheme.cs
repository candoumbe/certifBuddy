using System.Windows;
using System.Windows.Interop;
using CertifBuddy.Core;
using Microsoft.Win32;

namespace CertifBuddy.Desktop;

/// <summary>
/// Publishes the active Magellan colour scheme as application resources and keeps it in sync with
/// the user's preference and, for <see cref="ThemePreference.System"/>, with the Windows app mode.
/// </summary>
internal static class MagellanTheme
{
    private static bool _isWindowHandlerRegistered;
    private static bool _isListeningToSystem;

    public static string Preference { get; private set; } = ThemePreference.System;

    public static MagellanColorScheme Current { get; private set; } = MagellanColorScheme.Light;

    /// <summary>Raised on the UI thread when the effective colour scheme changes.</summary>
    public static event EventHandler? Changed;

    /// <summary>Applies the saved preference and starts following Windows theme changes.</summary>
    public static void Initialize(string preference)
    {
        if (!_isWindowHandlerRegistered)
        {
            EventManager.RegisterClassHandler(
                typeof(Window),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler(Window_Loaded));
            _isWindowHandlerRegistered = true;
        }

        if (!_isListeningToSystem)
        {
            SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
            _isListeningToSystem = true;
        }

        SetPreference(preference);
    }

    public static void Shutdown()
    {
        if (_isListeningToSystem)
        {
            SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
            _isListeningToSystem = false;
        }
    }

    public static void SetPreference(string preference)
    {
        if (!ThemePreference.IsValid(preference))
        {
            throw new ArgumentOutOfRangeException(nameof(preference), preference, null);
        }

        Preference = preference;
        Apply();
    }

    private static void Apply()
    {
        var application = Application.Current
            ?? throw new InvalidOperationException("The WPF application is not initialized.");
        var scheme = ThemePreference.UsesDarkScheme(Preference, SystemThemeReader.AppsUseDarkTheme())
            ? MagellanColorScheme.Dark
            : MagellanColorScheme.Light;
        foreach (var (key, brush) in scheme.ResourceBrushes)
        {
            application.Resources[key] = brush;
        }

        var hasChanged = !ReferenceEquals(scheme, Current);
        Current = scheme;
        foreach (Window window in application.Windows)
        {
            ApplyTitleBar(window);
        }

        if (hasChanged)
        {
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }

    private static void SystemEvents_UserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General || Preference != ThemePreference.System)
        {
            return;
        }

        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (Preference == ThemePreference.System)
            {
                Apply();
            }
        });
    }

    private static void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is Window window)
        {
            ApplyTitleBar(window);
        }
    }

    // Asks DWM to draw the caption and borders in the matching colour mode (Windows 10 20H1+).
    private static void ApplyTitleBar(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var useDarkMode = Current.IsDark ? 1 : 0;
        _ = NativeMethods.DwmSetWindowAttribute(
            handle,
            NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE,
            ref useDarkMode,
            sizeof(int));
    }
}
