using System.Windows;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

public partial class ReviewInvitationWindow : Window
{
    private const double InvitationGap = 8;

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

    public void PlaceNextTo(ScreenRect companionBounds, ScreenRect workArea)
    {
        var placement = CompanionLayout.PlaceBubble(
            workArea,
            companionBounds,
            new ScreenSize(Width, Height),
            InvitationGap);
        Left = placement.Bounds.Left;
        Top = placement.Bounds.Top;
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
