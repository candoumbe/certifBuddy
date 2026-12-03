using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CertifBuddy.Core;

namespace CertifBuddy.AvatarAssets;

/// <summary>
/// Planche de validation d'un preset exporté : une ligne par animation, chaque frame lue par WPF depuis ses PNG
/// à l'échelle cible (4 DIP par pixel logique) sur un damier qui révèle la transparence.
/// </summary>
internal static class PresetSheet
{
    private const double Gap = 8;
    private const double LabelWidth = 200;

    public static RgbaImage Render(string directory, int scale)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        var manifest = AvatarAssetManifest.Load(directory);
        var cell = manifest.LogicalWidth * scale;
        var checker = CreateChecker(scale * 4);

        var panel = new StackPanel { Background = new SolidColorBrush(Color.FromRgb(250, 248, 243)) };
        panel.Children.Add(Text($"{manifest.PresetId} · contrat {manifest.ContractVersion} · {manifest.Source.Tool} {manifest.Source.ToolVersion} · {cell}×{cell} DIP", 18, FontWeights.Bold, new Thickness(Gap, Gap, Gap, 0)));
        foreach (var animation in manifest.Animations)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(Gap, Gap, Gap, 0) };
            var label = new StackPanel { Width = LabelWidth, VerticalAlignment = VerticalAlignment.Center };
            label.Children.Add(Text(animation.Id, 16, FontWeights.Bold, default));
            label.Children.Add(Text(animation.Loop ? "boucle" : "une fois, puis état stable", 12, FontWeights.Normal, default));
            row.Children.Add(label);
            foreach (var frame in animation.Frames)
            {
                var stack = new StackPanel { Margin = new Thickness(0, 0, Gap, 0) };
                var grid = new Grid { Width = cell, Height = cell, Background = checker };
                var image = new Image { Source = WpfRenderCheck.LoadWithWpf(Path.Combine(directory, frame.Path)), Width = cell, Height = cell, Stretch = Stretch.Fill };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
                grid.Children.Add(image);
                stack.Children.Add(grid);
                stack.Children.Add(Text($"{Path.GetFileNameWithoutExtension(frame.Path)} · {frame.DurationMs} ms", 12, FontWeights.Normal, new Thickness(0, 2, 0, 0)));
                row.Children.Add(stack);
            }

            panel.Children.Add(row);
        }

        panel.Children.Add(new Border { Height = Gap });
        panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        panel.Arrange(new Rect(panel.DesiredSize));
        panel.UpdateLayout();
        var target = new RenderTargetBitmap((int)Math.Ceiling(panel.ActualWidth), (int)Math.Ceiling(panel.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        target.Render(panel);
        return RgbaImage.FromBitmapSource(target);
    }

    /// <summary>Écrit un preset de brouillon directement depuis un kit de poses, sans Atelier, pour itérer sur le dessin.</summary>
    public static void WriteDraft(PoseKit kit, string outputDirectory)
    {
        var frames = new Dictionary<string, RgbaImage>(StringComparer.Ordinal);
        var animations = new List<AvatarAnimation>();
        foreach (var group in kit.ComposeAll().GroupBy(f => f.Animation))
        {
            var animationFrames = new List<AvatarFrame>();
            foreach (var (spec, index, pixels) in group)
            {
                var image = kit.ToImage(pixels);
                var path = $"{spec.Id}/{index:D2}.png";
                frames.Add(path, image);
                animationFrames.Add(new AvatarFrame(path, spec.FrameDurationsMs[index], image.Sha256()));
            }

            animations.Add(new AvatarAnimation(group.Key.Id, group.Key.Loop, animationFrames));
        }

        var manifest = new AvatarAssetManifest(
            AvatarAssetManifest.CurrentContractVersion,
            kit.PresetId,
            AvatarStoryboard.LogicalSize,
            AvatarStoryboard.LogicalSize,
            new AssetProvenance("pose-kit-draft", "1", "draft"),
            animations,
            kit.MirrorMoveWhenGoingLeft);
        AssetNormalizer.Write(new AssetNormalizer.NormalizedPreset(manifest, frames), outputDirectory);
    }

    private static TextBlock Text(string text, double size, FontWeight weight, Thickness margin) => new()
    {
        Text = text,
        FontFamily = new FontFamily("Segoe UI"),
        FontSize = size,
        FontWeight = weight,
        Foreground = new SolidColorBrush(Color.FromRgb(32, 43, 58)),
        Margin = margin,
    };

    private static DrawingBrush CreateChecker(double square)
    {
        var light = new SolidColorBrush(Color.FromRgb(236, 236, 236));
        var dark = new SolidColorBrush(Color.FromRgb(200, 206, 214));
        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing(light, null, new RectangleGeometry(new Rect(0, 0, 2, 2))));
        drawing.Children.Add(new GeometryDrawing(dark, null, new RectangleGeometry(new Rect(0, 0, 1, 1))));
        drawing.Children.Add(new GeometryDrawing(dark, null, new RectangleGeometry(new Rect(1, 1, 1, 1))));
        return new DrawingBrush(drawing)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, square * 2, square * 2),
            ViewportUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.Fill,
        };
    }
}
