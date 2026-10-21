using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace CertifBuddy.AvatarAssets;

/// <summary>
/// Fenêtre de bureau transparente et sans focus, comme le compagnon : joue une animation du manifeste
/// en respectant ordre, durées et boucle. Sert à la vérification visuelle du spike uniquement.
/// </summary>
internal sealed class PreviewWindow : Window
{
    private readonly AvatarAnimation animation;
    private readonly BitmapImage[] bitmaps;
    private readonly Image image;
    private readonly DispatcherTimer timer = new();
    private readonly Stopwatch clock = new();
    private int current;

    public PreviewWindow(string directory, string animationId, int scale)
    {
        var manifest = AvatarAssetManifest.Load(directory);
        animation = manifest.Animations.SingleOrDefault(a => a.Id == animationId)
            ?? throw new InvalidDataException($"Animation « {animationId} » absente du manifeste.");
        bitmaps = animation.Frames.Select(f => WpfRenderCheck.LoadWithWpf(Path.Combine(directory, f.Path))).ToArray();

        image = new Image
        {
            Width = manifest.LogicalWidth * scale,
            Height = manifest.LogicalHeight * scale,
            Stretch = Stretch.Fill,
            SnapsToDevicePixels = true,
            Source = bitmaps[0],
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        UseLayoutRounding = true;
        Content = image;

        timer.Tick += (_, _) => Advance();
        Loaded += (_, _) => Start();
    }

    /// <summary>Changements de frame observés : index dans l'animation et instant en millisecondes.</summary>
    public List<(int Frame, long ElapsedMs)> Timeline { get; } = [];

    private void Start()
    {
        clock.Start();
        ShowFrame(0);
    }

    private void Advance()
    {
        timer.Stop();
        var next = current + 1;
        if (next >= bitmaps.Length)
        {
            if (!animation.Loop)
            {
                return;
            }

            next = 0;
        }

        ShowFrame(next);
    }

    private void ShowFrame(int index)
    {
        current = index;
        image.Source = bitmaps[index];
        Timeline.Add((index, clock.ElapsedMilliseconds));
        timer.Interval = TimeSpan.FromMilliseconds(animation.Frames[index].DurationMs);
        timer.Start();
    }

    /// <summary>Capture la zone d'écran autour de la fenêtre, bureau compris, pour prouver la transparence.</summary>
    public void CaptureScreen(string path, int margin)
    {
        var toDevice = PresentationSource.FromVisual(this)!.CompositionTarget!.TransformToDevice;
        var topLeft = toDevice.Transform(new Point(Left, Top));
        var bottomRight = toDevice.Transform(new Point(Left + ActualWidth, Top + ActualHeight));
        var x = (int)topLeft.X - margin;
        var y = (int)topLeft.Y - margin;
        var width = (int)(bottomRight.X - topLeft.X) + (2 * margin);
        var height = (int)(bottomRight.Y - topLeft.Y) + (2 * margin);

        using var bitmap = new System.Drawing.Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(x, y, 0, 0, new System.Drawing.Size(width, height));
        }

        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }
}
