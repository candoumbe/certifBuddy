using System.Runtime.InteropServices;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using CertifBuddy.Desktop;

namespace CertifBuddy.Tests;

public sealed partial class PackageQuestionsWindowTests
{
    private static void VerifyCompanionContextMenu_ClosesOnApplicationDeactivation()
    {
        var companion = new CompanionWindow(null, null, null);
        var actionCount = 0;
        var companionSettingsRequests = 0;
        companion.HideRequested += () => actionCount++;
        companion.AssistantToggleRequested += () => actionCount++;
        companion.ShowApplicationRequested += () => actionCount++;
        companion.CompanionSettingsRequested += () => companionSettingsRequests++;
        companion.ExitRequested += () => actionCount++;
        companion.WanderingToggleRequested += () => actionCount++;
        try
        {
            companion.Show();
            var menu = Control<ContextMenu>(companion, "CompanionContextMenu");
            CollectionAssert.AreEqual(
                new[]
                {
                    "ShowApplicationMenuItem",
                    string.Empty,
                    "NextQuestionCountdown",
                    "HideCompanionMenuItem",
                    "AssistantMenuItem",
                    "CompanionSettingsMenuItem",
                    "CompanionWanderingMenuItem",
                    string.Empty,
                    "ExitApplicationMenuItem"
                },
                menu.Items.Cast<FrameworkElement>().Select(item => item.Name).ToArray());
            menu.PlacementTarget = Control<Grid>(companion, "CompanionSurface");
            for (var opening = 0; opening < 2; opening++)
            {
                typeof(CompanionWindow).GetMethod("CompanionSurface_ContextMenuOpening",
                    BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(companion, [menu.PlacementTarget, null]);
                menu.IsOpen = true;
                companion.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                Assert.IsTrue(menu.IsOpen, $"Menu opening {opening + 1} must stay open.");
                var ownerHandle = new WindowInteropHelper(companion).Handle;
                SendMessage(ownerHandle, 0x001C, new IntPtr(1), IntPtr.Zero);
                Assert.IsTrue(menu.IsOpen, "Application activation must not dismiss the menu.");

                // Windows sends WM_ACTIVATEAPP when a click outside switches to another application.
                SendMessage(ownerHandle, 0x001C, IntPtr.Zero, IntPtr.Zero);
                companion.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                Assert.IsFalse(menu.IsOpen, "Leaving the application must dismiss the context menu.");
                Assert.AreEqual(0, actionCount, "Dismissing the menu must not select an action.");
                Assert.IsTrue(companion.IsVisible);
                SendMessage(ownerHandle, 0x001C, new IntPtr(1), IntPtr.Zero);
            }

            Control<MenuItem>(companion, "CompanionSettingsMenuItem")
                .RaiseEvent(new System.Windows.RoutedEventArgs(MenuItem.ClickEvent));
            Assert.AreEqual(1, companionSettingsRequests);
            Assert.AreEqual(0, actionCount);
            Control<MenuItem>(companion, "ShowApplicationMenuItem")
                .RaiseEvent(new System.Windows.RoutedEventArgs(MenuItem.ClickEvent));
            Control<MenuItem>(companion, "ExitApplicationMenuItem")
                .RaiseEvent(new System.Windows.RoutedEventArgs(MenuItem.ClickEvent));
            Assert.AreEqual(2, actionCount);
        }
        finally
        {
            companion.CloseForShutdown();
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
}
