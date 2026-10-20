using System.Windows;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class App : Application
{
    private SingleInstanceCoordinator? _singleInstanceCoordinator;
    private LocalDatabase? _localDatabase;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            _singleInstanceCoordinator = new SingleInstanceCoordinator();
            if (!_singleInstanceCoordinator.IsPrimaryInstance)
            {
                var activated = await _singleInstanceCoordinator.NotifyExistingInstanceAsync();
                if (!activated)
                {
                    MessageBox.Show(
                        "L’instance déjà ouverte n’a pas répondu. Réessayez dans quelques instants.",
                        "Certif Buddy",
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
            var assistantSession = new AssistantSession(localStore.GetSettings().AssistantEnabled);
            var mainWindow = new MainWindow(assistantSession, localStore);
            MainWindow = mainWindow;
            var listenerTask = _singleInstanceCoordinator.StartActivationListener(
                () => Dispatcher.BeginInvoke(ActivateMainWindow));
            _ = ObserveActivationListenerAsync(listenerTask);
            mainWindow.Show();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"Certif Buddy n’a pas pu démarrer : {exception.Message}",
                "Certif Buddy",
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
                $"Le service d’activation de Certif Buddy a échoué : {exception.Message}",
                "Certif Buddy",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown();
        }
    }
}
