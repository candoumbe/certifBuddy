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
    [STATestMethod]
    public void CompanionAndTrayMenus_StayInSync()
    {
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        var previousLanguage = UiResources.CurrentLanguage;
        UiResources.SetLanguage("fr");
        try
        {
            VerifyCompanionContextMenu_ClosesOnApplicationDeactivation();
            VerifyTrayIconBehavior();
        }
        finally
        {
            UiResources.SetLanguage(previousLanguage);
            application.Shutdown();
        }
    }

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
            Assert.AreEqual(UiText.Get("CompanionSettingsShortcut", "fr"), TrayItem(tray, "CompanionSettings").Text);
            Assert.AreEqual(UiText.Get("ExitApplication", "fr"), TrayItem(tray, "ExitApplication").Text);
            Assert.IsFalse(TrayItem(tray, "NextQuestionCountdown").Available);
            Assert.IsTrue(tray.HasRightClickMenu, "Right click must expose the notification icon menu.");
            Assert.AreEqual("ShowApplication", tray.Menu.Items[0].Name);
            Assert.IsInstanceOfType<Forms.ToolStripSeparator>(tray.Menu.Items[1]);
            Assert.AreEqual("NextQuestionCountdown", tray.Menu.Items[2].Name);
            Assert.AreEqual("CompanionVisibility", tray.Menu.Items[3].Name);
            Assert.AreEqual("Assistant", tray.Menu.Items[4].Name);
            Assert.AreEqual("CompanionSettings", tray.Menu.Items[5].Name);
            Assert.AreEqual("CompanionWandering", tray.Menu.Items[6].Name);
            Assert.IsInstanceOfType<Forms.ToolStripSeparator>(tray.Menu.Items[7]);
            Assert.AreEqual("ExitApplication", tray.Menu.Items[8].Name);
            tray.ShowMenu(new System.Drawing.Point(200, 200));
            Assert.IsTrue(tray.Menu.Visible);
            tray.Menu.Close();

            typeof(CompanionTrayIcon).GetMethod(
                "NotifyIcon_MouseClick",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(tray, [null, new Forms.MouseEventArgs(Forms.MouseButtons.Left, 1, 200, 200, 0)]);
            PumpUntil(() => window.IsVisible);
            Assert.IsFalse(tray.Menu.Visible, "Left click opens the application, not the context menu.");
            SystemCommands.CloseWindow(window);
            PumpUntil(() => !window.IsVisible);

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
