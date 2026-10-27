using System.IO;
using System.Security;
using Microsoft.Win32;

namespace CertifBuddy.Desktop;

/// <summary>
/// Registers Certif Buddy in the current user's Windows startup programs so that it starts
/// in the background when the session opens.
/// </summary>
internal sealed class StartupRegistration
{
    /// <summary>Command-line argument used by the startup entry to start without the main window.</summary>
    public const string BackgroundArgument = "--startup";

    internal const string DefaultRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    internal const string DefaultValueName = "CertifBuddy";

    private readonly string _runKeyPath;
    private readonly string _valueName;
    private readonly string _executablePath;

    public StartupRegistration()
        : this(
            DefaultRunKeyPath,
            DefaultValueName,
            Environment.ProcessPath
                ?? throw new InvalidOperationException("Le chemin de l’exécutable est introuvable."))
    {
    }

    internal StartupRegistration(string runKeyPath, string valueName, string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(runKeyPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(valueName);
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        _runKeyPath = runKeyPath;
        _valueName = valueName;
        _executablePath = executablePath;
    }

    /// <summary>Gets the command written in the startup entry.</summary>
    public string Command => $"\"{_executablePath}\" {BackgroundArgument}";

    public static bool IsBackgroundStart(IEnumerable<string> arguments) =>
        arguments.Any(argument => string.Equals(argument, BackgroundArgument, StringComparison.OrdinalIgnoreCase));

    /// <summary>Reads the command currently registered, or <see langword="null"/> when absent.</summary>
    public string? ReadRegisteredCommand()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_runKeyPath, writable: false);
        return key?.GetValue(_valueName) as string;
    }

    /// <summary>
    /// Adds or removes the startup entry. The entry is rewritten when enabled so that it follows
    /// the executable when the application has been moved or updated.
    /// </summary>
    /// <exception cref="StartupRegistrationException">The registry could not be updated.</exception>
    public void Apply(bool enabled)
    {
        try
        {
            if (enabled)
            {
                using var key = Registry.CurrentUser.CreateSubKey(_runKeyPath, writable: true);
                if (!string.Equals(key.GetValue(_valueName) as string, Command, StringComparison.Ordinal))
                {
                    key.SetValue(_valueName, Command, RegistryValueKind.String);
                }

                return;
            }

            using var existingKey = Registry.CurrentUser.OpenSubKey(_runKeyPath, writable: true);
            existingKey?.DeleteValue(_valueName, throwOnMissingValue: false);
        }
        catch (Exception exception) when (exception is SecurityException
            or UnauthorizedAccessException
            or IOException)
        {
            throw new StartupRegistrationException(exception);
        }
    }
}

internal sealed class StartupRegistrationException(Exception innerException)
    : Exception(innerException.Message, innerException);
