using System.Windows;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

public partial class ReviewInvitationWindow : Window
{
    private const double NotificationMargin = 12;

    public ReviewInvitationWindow(int snoozeMinutes, string snoozeButtonText)
    {
        SnoozeMinutes = snoozeMinutes;
        InitializeComponent();
        SnoozeButton.Content = snoozeButtonText;
        System.Windows.Automation.AutomationProperties.SetName(SnoozeButton, snoozeButtonText);
    }

    public event EventHandler? ShowRequested;
    public event EventHandler? Snoozed;
    public event EventHandler? PauseRequested;
    public int SnoozeMinutes { get; }

    /// <summary>
    /// Places the invitation in the bottom-right corner of the primary work area, at the level of
    /// the notification area icon, like Windows notifications: the companion is hidden at that time.
    /// </summary>
    public void PlaceNearNotificationArea()
    {
        var workArea = SystemParameters.WorkArea;
        var topLeft = CompanionLayout.PlaceNotification(
            new ScreenRect(workArea.Left, workArea.Top, workArea.Width, workArea.Height),
            new ScreenSize(Width, Height),
            NotificationMargin);
        Left = topLeft.X;
        Top = topLeft.Y;
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        NonActivatingWindow.Apply(this);
    }

    private void ShowButton_Click(object sender, RoutedEventArgs e)
    {
        ShowButton.IsEnabled = false;
        ShowRequested?.Invoke(this, EventArgs.Empty);
    }

    private void SnoozeButton_Click(object sender, RoutedEventArgs e)
    {
        SnoozeButton.IsEnabled = false;
        Snoozed?.Invoke(this, EventArgs.Empty);
    }

    private void PauseButton_Click(object sender, RoutedEventArgs e)
    {
        PauseButton.IsEnabled = false;
        PauseRequested?.Invoke(this, EventArgs.Empty);
    }
}
