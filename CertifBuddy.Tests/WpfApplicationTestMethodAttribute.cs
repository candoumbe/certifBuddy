using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using CertifBuddy.Desktop;

namespace CertifBuddy.Tests;

/// <summary>Runs application-dependent WPF tests on the same process-lifetime STA.</summary>
public sealed class WpfApplicationTestMethodAttribute : TestMethodAttribute
{
    public WpfApplicationTestMethodAttribute(
        [CallerFilePath] string callerFilePath = "",
        [CallerLineNumber] int callerLineNumber = -1)
        : base(callerFilePath, callerLineNumber)
    {
    }

    public override Task<TestResult[]> ExecuteAsync(ITestMethod testMethod) =>
        WpfApplicationHost.RunAsync(() => base.ExecuteAsync(testMethod));
}

internal static class WpfApplicationHost
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly Lazy<Dispatcher> UiDispatcher = new(StartDispatcher);

    internal static async Task<T> RunAsync<T>(Func<Task<T>> test)
    {
        await Gate.WaitAsync();
        try
        {
            return await UiDispatcher.Value.InvokeAsync(async () =>
            {
                var application = Application.Current;
                var previousLanguage = UiResources.CurrentLanguage;
                var previousPreset = UiResources.CurrentAvatarPresetId;
                var previousTheme = MagellanTheme.Preference;
                var previousContext = SynchronizationContext.Current;
                try
                {
                    return await test();
                }
                finally
                {
                    try
                    {
                        CloseWindows(application);
                    }
                    finally
                    {
                        try
                        {
                            UiResources.SetLanguage(previousLanguage);
                            UiResources.SetAvatarPreset(previousPreset);
                            MagellanTheme.SetPreference(previousTheme);
                        }
                        finally
                        {
                            application.Resources.Clear();
                            application.Resources.MergedDictionaries.Clear();
                            SynchronizationContext.SetSynchronizationContext(previousContext);
                        }
                    }
                }
            }).Task.Unwrap();
        }
        finally
        {
            Gate.Release();
        }
    }

    private static void CloseWindows(Application application)
    {
        foreach (var window in application.Windows.Cast<Window>().ToArray())
        {
            switch (window)
            {
                case ReviewPromptWindow prompt:
                    prompt.CloseIfOpen();
                    break;
                case CompanionWindow companion:
                    companion.CloseForShutdown();
                    break;
                default:
                    window.Close();
                    break;
            }
        }

        var remaining = application.Windows.Cast<Window>().Select(window => window.GetType().Name).ToArray();
        if (remaining.Length != 0)
        {
            throw new InvalidOperationException($"WPF test left windows open: {string.Join(", ", remaining)}");
        }
    }

    private static Dispatcher StartDispatcher()
    {
        var ready = new TaskCompletionSource<Dispatcher>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                SynchronizationContext.SetSynchronizationContext(
                    new DispatcherSynchronizationContext(application.Dispatcher));
                ready.SetResult(application.Dispatcher);
            }
            catch (Exception exception)
            {
                ready.TrySetException(exception);
                return;
            }

            Dispatcher.Run();
        })
        {
            IsBackground = true,
            Name = "WPF test application"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.GetAwaiter().GetResult();
    }
}
