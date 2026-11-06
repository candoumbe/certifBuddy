using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using CertifBuddy.Core;
using CertifBuddy.Desktop;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace CertifBuddy.Tests;

public sealed partial class PackageQuestionsWindowTests
{
    // WPF allows only one Application per test process; reuse the existing STA UI test host.
    private void VerifyTrayIconBehavior()
    {
        var synchronizationContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(
            new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        var originalSettings = Store.GetSettings();
        Store.SaveSettings(originalSettings with { UiLanguage = "fr", LaunchAtStartup = true });
        UiResources.SetLanguage("fr");
        var testKeyPath = $@"Software\CertifBuddyTests\{Guid.NewGuid():N}";
        var registration = new StartupRegistration($@"{testKeyPath}\Run", "CertifBuddy", @"C:\Apps\CertifBuddy.exe");
        var companions = Application.Current.Windows.OfType<CompanionWindow>().ToHashSet();
        var window = new MainWindow(
            new AssistantSession(),
            Store,
            () => false,
            registration,
            createTrayIcon: true);
        var closed = false;
        window.Closed += (_, _) => closed = true;
        try
        {
            var companion = Application.Current.Windows.OfType<CompanionWindow>()
                .Single(candidate => !companions.Contains(candidate));
            var tray = window.TrayIcon ?? throw new AssertFailedException("The tray icon was not created.");

            window.StartInBackground();
            PumpUntil(() => companion.IsVisible);
            Assert.IsFalse(window.IsVisible, "A background start must not show the main window.");

            var visibility = TrayItem(tray, "CompanionVisibility");
            Assert.AreEqual(UiText.Get("HideCompanion", "fr"), visibility.Text);
            Assert.AreEqual(UiText.Get("ResumeAssistant", "fr"), TrayItem(tray, "Assistant").Text);
            Assert.AreEqual(UiText.Get("ShowApplication", "fr"), TrayItem(tray, "ShowApplication").Text);
            Assert.AreEqual(UiText.Get("ExitApplication", "fr"), TrayItem(tray, "ExitApplication").Text);
            Assert.IsFalse(TrayItem(tray, "NextQuestionCountdown").Available);
            Assert.IsTrue(tray.HasRightClickMenu, "Right click must expose the same controls as left click.");
            tray.ShowMenu(new System.Drawing.Point(200, 200));
            Assert.IsTrue(tray.Menu.Visible);
            tray.Menu.Close();

            visibility.PerformClick();
            PumpUntil(() => !companion.IsVisible);
            Assert.AreEqual(UiText.Get("ShowCompanion", "fr"), visibility.Text);
            Assert.AreEqual(UiText.Get("ShowCompanion", "fr"),
                Control<Button>(window, "CompanionVisibilityButton").Content);
            visibility.PerformClick();
            PumpUntil(() => companion.IsVisible);
            Assert.AreEqual(UiText.Get("HideCompanion", "fr"), visibility.Text);

            var wandering = Store.GetSettings().CompanionWanderingEnabled;
            TrayItem(tray, "CompanionWandering").PerformClick();
            PumpUntil(() => Store.GetSettings().CompanionWanderingEnabled != wandering);
            Assert.AreEqual(!wandering, companion.IsWanderingEnabled);
            TrayItem(tray, "CompanionWandering").PerformClick();
            PumpUntil(() => Store.GetSettings().CompanionWanderingEnabled == wandering);

            TrayItem(tray, "ShowApplication").PerformClick();
            PumpUntil(() => window.IsVisible);
            SystemCommands.CloseWindow(window);
            PumpUntil(() => !window.IsVisible);
            Assert.IsFalse(closed, "Closing the main window must keep the application running.");
            Assert.IsTrue(companion.IsVisible, "The companion keeps running when the main window is closed.");
            Assert.AreSame(tray, window.TrayIcon);

            var launchAtStartup = Control<ToggleButton>(window, "LaunchAtStartupToggle");
            Assert.IsTrue(launchAtStartup.IsChecked);
            launchAtStartup.IsChecked = false;
            Assert.IsFalse(Store.GetSettings().LaunchAtStartup);
            Assert.IsNull(registration.ReadRegisteredCommand());
            launchAtStartup.IsChecked = true;
            Assert.IsTrue(Store.GetSettings().LaunchAtStartup);
            Assert.AreEqual("\"C:\\Apps\\CertifBuddy.exe\" --startup", registration.ReadRegisteredCommand());

            TrayItem(tray, "ExitApplication").PerformClick();
            PumpUntil(() => closed);
            Assert.IsNull(window.TrayIcon);
            Assert.IsFalse(Application.Current.Windows.OfType<CompanionWindow>().Contains(companion));
        }
        finally
        {
            if (!closed)
            {
                window.Close();
            }

            Store.SaveSettings(originalSettings);
            UiResources.SetLanguage(originalSettings.UiLanguage);
            Registry.CurrentUser.DeleteSubKeyTree(testKeyPath, throwOnMissingSubKey: false);
            SynchronizationContext.SetSynchronizationContext(synchronizationContext);
        }
    }

    private static Forms.ToolStripMenuItem TrayItem(CompanionTrayIcon tray, string name) =>
        tray.Menu.Items[name] as Forms.ToolStripMenuItem
            ?? throw new AssertFailedException($"Tray menu item {name} is missing.");
}
