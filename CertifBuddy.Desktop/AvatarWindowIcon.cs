using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

internal static class AvatarWindowIcon
{
    private const int IconSize = 256;
    private static ImageSource? _current;

    /// <summary>Raised when the avatar icon shared by the windows and the notification area changes.</summary>
    public static event Action<ImageSource>? Changed;

    public static ImageSource? Current => _current;

    public static void Initialize()
    {
        EventManager.RegisterClassHandler(
            typeof(Window),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(ApplyCurrentIconToWindow));
    }

    public static ImageSource Create(LoadedAvatarPreset preset)
    {
        var frame = preset.GetSequence(AvatarStoryboard.Idle).Frames[0];
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
            context.DrawImage(frame, new Rect(0, 0, IconSize, IconSize));
        }

        var bitmap = new RenderTargetBitmap(IconSize, IconSize, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    public static void Apply(ImageSource icon)
    {
        _current = icon;
        foreach (Window window in Application.Current.Windows)
        {
            window.Icon = icon;
        }

        Changed?.Invoke(icon);
    }

    private static void ApplyCurrentIconToWindow(object sender, RoutedEventArgs e)
    {
        // Windows keep the static app.ico from XAML until an avatar icon has been applied.
        if (_current is not null && sender is Window window)
        {
            window.Icon = _current;
        }
    }
}
