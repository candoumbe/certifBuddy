using System.Windows;
using System.Windows.Media;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

public partial class ReviewInvitationWindow : Window
{
    private const double CompanionGap = 12;
    private ScreenRect? _companionBounds;
    private ScreenRect _workArea;

    public ReviewInvitationWindow(int snoozeMinutes, string snoozeButtonText)
    {
        SnoozeMinutes = snoozeMinutes;
        InitializeComponent();
        SnoozeButton.Content = snoozeButtonText;
        System.Windows.Automation.AutomationProperties.SetName(SnoozeButton, snoozeButtonText);
    }

    public event EventHandler? ShowRequested;
    public event EventHandler? Snoozed;
    public int SnoozeMinutes { get; }

    public void PlaceNextTo(ScreenRect companionBounds, ScreenRect workArea)
    {
        _companionBounds = companionBounds;
        _workArea = workArea;
        UpdatePlacement();
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e) => UpdatePlacement();

    private void UpdatePlacement()
    {
        if (_companionBounds is not { } companionBounds)
        {
            return;
        }

        var height = ActualHeight > 0 ? ActualHeight : 100;
        var placement = CompanionLayout.PlaceBubble(
            _workArea,
            companionBounds,
            new ScreenSize(Width, height),
            CompanionGap);
        Left = placement.Bounds.Left;
        Top = placement.Bounds.Top;
        TailLeft.Visibility = placement.Side == BubbleSide.Right ? Visibility.Visible : Visibility.Collapsed;
        TailRight.Visibility = placement.Side == BubbleSide.Left ? Visibility.Visible : Visibility.Collapsed;
        var tailOffset = companionBounds.Top + companionBounds.Height / 2 - Top - height / 2;
        TailLeft.RenderTransform = new TranslateTransform(0, tailOffset);
        TailRight.RenderTransform = new TranslateTransform(0, tailOffset);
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

}
