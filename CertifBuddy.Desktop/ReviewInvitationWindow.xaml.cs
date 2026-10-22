using System.Windows;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

public partial class ReviewInvitationWindow : Window
{
    private const double InvitationGap = 8;

    public ReviewInvitationWindow()
    {
        InitializeComponent();
    }

    public event EventHandler? Accepted;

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

    private void AcceptButton_Click(object sender, RoutedEventArgs e)
    {
        AcceptButton.IsEnabled = false;
        Accepted?.Invoke(this, EventArgs.Empty);
    }
}
