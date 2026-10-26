using System.Windows;
using System.Windows.Threading;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class App : Application
{
    private SingleInstanceCoordinator? _singleInstanceCoordinator;
    private LocalDatabase? _localDatabase;
    private bool _isClosingAfterUnexpectedError;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += App_DispatcherUnhandledException;

        try
        {
            _singleInstanceCoordinator = new SingleInstanceCoordinator();
            if (!_singleInstanceCoordinator.IsPrimaryInstance)
            {
                var activated = await _singleInstanceCoordinator.NotifyExistingInstanceAsync();
                if (!activated)
                {
                    MessageBox.Show(
                        UiText.Get("StartupInstanceUnresponsive"),
                        UiText.Get("ApplicationTitle"),
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }

                Shutdown();
                return;
            }

            _localDatabase = new LocalDatabase();
            _localDatabase.Initialize();
            var localStore = new LocalStore(_localDatabase);
            localStore.RecoverOpenReviews(DateTimeOffset.UtcNow);
            var settings = localStore.GetSettings();
            UiResources.SetLanguage(settings.UiLanguage);
            var assistantSession = new AssistantSession(
                settings.AssistantEnabled,
                TimeSpan.FromSeconds(settings.IntervalSeconds),
                questionsPerSeries: settings.QuestionsPerSeries,
                useFixedSchedule: settings.UseFixedSchedule,
                dailyReviewSlots: settings.DailyReviewSlots);
            AvatarWindowIcon.Initialize();
            var mainWindow = new MainWindow(assistantSession, localStore);
            MainWindow = mainWindow;
            var listenerTask = _singleInstanceCoordinator.StartActivationListener(
                () => Dispatcher.BeginInvoke(ActivateMainWindow));
            _ = ObserveActivationListenerAsync(listenerTask);
            mainWindow.Show();
        }
        catch (LocalStorageException exception)
        {
            var databaseFilePath = _localDatabase?.DatabaseFilePath
                ?? LocalDataPaths.GetDatabaseFilePath();
            MessageBox.Show(
                LocalStorageErrorText.FormatStartupFailure(
                    exception,
                    databaseFilePath,
                    UiResources.CurrentLanguage),
                UiText.Get("ApplicationTitle", UiResources.CurrentLanguage),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"{UiText.Get("StartupFailure", UiResources.CurrentLanguage)}{Environment.NewLine}"
                + UiText.Format("StorageDiagnostic", UiResources.CurrentLanguage, exception.Message),
                UiText.Get("ApplicationTitle", UiResources.CurrentLanguage),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstanceCoordinator?.Dispose();
        base.OnExit(e);
    }

    // Handling UI-thread exceptions here keeps the runtime from writing their details,
    // which could include card content, to Windows diagnostic logs.
    private void App_DispatcherUnhandledException(
        object sender,
        DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        if (_isClosingAfterUnexpectedError)
        {
            return;
        }

        _isClosingAfterUnexpectedError = true;
        var language = UiResources.CurrentLanguage;
        var message = e.Exception is LocalStorageException storageException
            ? LocalStorageErrorText.Format("UnexpectedErrorMessage", storageException, language)
            : $"{UiText.Get("UnexpectedErrorMessage", language)}{Environment.NewLine}"
                + UiText.Format("StorageDiagnostic", language, e.Exception.GetType().Name);
        MessageBox.Show(
            message,
            UiText.Get("ApplicationTitle", language),
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        Shutdown(1);
    }

    private void ActivateMainWindow()
    {
        if (MainWindow is not { } mainWindow)
        {
            return;
        }

        if (mainWindow.WindowState == WindowState.Minimized)
        {
            mainWindow.WindowState = WindowState.Normal;
        }

        if (!mainWindow.IsVisible)
        {
            mainWindow.Show();
        }

        mainWindow.Activate();
    }

    private async Task ObserveActivationListenerAsync(Task listenerTask)
    {
        try
        {
            await listenerTask;
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"{UiText.Get("ActivationServiceFailure", UiResources.CurrentLanguage)}{Environment.NewLine}"
                + UiText.Format("StorageDiagnostic", UiResources.CurrentLanguage, exception.Message),
                UiText.Get("ApplicationTitle", UiResources.CurrentLanguage),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown();
        }
    }
}
