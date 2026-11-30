using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CertifBuddy.AvatarAssets;

/// <summary>
/// Affiche chaque frame d'un preset dans des contrôles WPF <see cref="Image"/> (lecture PNG par WPF/WIC,
/// sans outil d'auteur) au-dessus d'un damier, puis contrôle le rendu pixel par pixel.
/// </summary>
internal static class WpfRenderCheck
{
    private static readonly byte[] CheckerLight = [236, 236, 236, 255];
    private static readonly byte[] CheckerDark = [64, 160, 96, 255];
    private const int Tolerance = 1;

    public sealed record Result(RgbaImage Rendered, int SampledPixels, int ForeignPixels, IReadOnlySet<int> PixelWidths, IReadOnlyList<string> Problems);

    public static Result Render(string directory, int scale, double dpi)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        var manifest = AvatarAssetManifest.Load(directory);
        var frames = manifest.Animations.SelectMany(a => a.Frames).ToList();
        var logicalWidth = manifest.LogicalWidth;
        var logicalHeight = manifest.LogicalHeight;
        var cellWidth = logicalWidth * scale;
        var cellHeight = logicalHeight * scale;
        var checker = CreateChecker(logicalWidth, logicalHeight);

        var canvas = new Canvas { Width = cellWidth * frames.Count, Height = cellHeight, SnapsToDevicePixels = true };
        for (var i = 0; i < frames.Count; i++)
        {
            canvas.Children.Add(CreateImage(checker.ToBitmapSource(), i * cellWidth, cellWidth, cellHeight));
            canvas.Children.Add(CreateImage(LoadWithWpf(Path.Combine(directory, frames[i].Path)), i * cellWidth, cellWidth, cellHeight));
        }

        var size = new Size(canvas.Width, canvas.Height);
        canvas.Measure(size);
        canvas.Arrange(new Rect(size));
        canvas.UpdateLayout();

        var factor = dpi / 96.0;
        var target = new RenderTargetBitmap(
            (int)Math.Round(canvas.Width * factor), (int)Math.Round(canvas.Height * factor), dpi, dpi, PixelFormats.Pbgra32);
        target.Render(canvas);
        var rendered = RgbaImage.FromBitmapSource(target);

        var problems = new List<string>();
        var sampled = 0;
        var foreign = 0;
        for (var i = 0; i < frames.Count; i++)
        {
            var source = RgbaImage.Load(Path.Combine(directory, frames[i].Path));
            var allowed = new List<byte[]>();
            var mismatches = 0;
            for (var y = 0; y < logicalHeight; y++)
            {
                for (var x = 0; x < logicalWidth; x++)
                {
                    var expected = Composite(source, checker, x, y);
                    if (!allowed.Any(color => Near(color, expected)))
                    {
                        allowed.Add(expected);
                    }

                    var px = (int)((i * cellWidth + (x + 0.5) * scale) * factor);
                    var py = (int)((y + 0.5) * scale * factor);
                    sampled++;
                    if (!Matches(rendered, px, py, expected))
                    {
                        mismatches++;
                    }
                }
            }

            var left = (int)Math.Ceiling(i * cellWidth * factor);
            var right = (int)Math.Floor((i + 1) * cellWidth * factor);
            for (var y = 0; y < rendered.Height; y++)
            {
                for (var x = left; x < right; x++)
                {
                    var pixel = rendered.Rgba.AsSpan(((y * rendered.Width) + x) * 4, 4).ToArray();
                    if (!allowed.Any(color => Near(color, pixel)))
                    {
                        foreign++;
                    }
                }
            }

            if (mismatches > 0)
            {
                problems.Add($"{frames[i].Path} : {mismatches} pixel(s) logique(s) rendus différemment de la source.");
            }
        }

        if (foreign > 0)
        {
            problems.Add($"{foreign} pixel(s) écran de couleur interpolée : rendu pixel art non net à ce DPI/échelle.");
        }

        var firstSource = RgbaImage.Load(Path.Combine(directory, frames[0].Path));
        var widths = MeasureCheckerRunWidths(rendered, firstSource, scale, factor);
        if (widths.Count == 0)
        {
            problems.Add("Impossible de mesurer la largeur des pixels logiques sur une ligne transparente.");
        }
        else if (widths.Count > 1)
        {
            problems.Add($"Pixels logiques de largeurs inégales à l'écran ({string.Join(", ", widths)} px) : choisir une échelle × DPI entière.");
        }

        return new Result(rendered, sampled, foreign, widths, problems);
    }

    /// <summary>Largeurs écran des cases du damier sur la plus longue ligne transparente de la première frame.</summary>
    private static SortedSet<int> MeasureCheckerRunWidths(RgbaImage rendered, RgbaImage source, int scale, double factor)
    {
        var widths = new SortedSet<int>();
        var bestY = -1;
        var bestStart = 0;
        var bestEnd = 0;
        for (var y = 0; y < source.Height; y++)
        {
            var start = 0;
            for (var x = 0; x <= source.Width; x++)
            {
                var transparent = x < source.Width && source.Rgba[((y * source.Width) + x) * 4 + 3] == 0;
                if (!transparent || x == source.Width)
                {
                    if (x - start > bestEnd - bestStart)
                    {
                        bestY = y;
                        bestStart = start;
                        bestEnd = x;
                    }

                    start = x + 1;
                }
            }
        }

        if (bestY < 0)
        {
            return widths;
        }

        var deviceY = (int)((bestY + 0.5) * scale * factor);
        var startDeviceX = (int)Math.Ceiling(bestStart * scale * factor);
        var endDeviceX = (int)Math.Floor(bestEnd * scale * factor);
        var runStart = startDeviceX;
        for (var x = startDeviceX + 1; x <= endDeviceX; x++)
        {
            if (x == endDeviceX || !rendered.Rgba.AsSpan(((deviceY * rendered.Width) + x) * 4, 4)
                    .SequenceEqual(rendered.Rgba.AsSpan(((deviceY * rendered.Width) + runStart) * 4, 4)))
            {
                // Ignore partial checker cells at the ends of the transparent run.
                if (runStart > startDeviceX && x < endDeviceX)
                {
                    widths.Add(x - runStart);
                }

                runStart = x;
            }
        }

        return widths;
    }

    internal static BitmapImage LoadWithWpf(string path)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(Path.GetFullPath(path), UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    private static Image CreateImage(ImageSource source, double left, double width, double height)
    {
        var image = new Image { Source = source, Width = width, Height = height, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        Canvas.SetLeft(image, left);
        Canvas.SetTop(image, 0);
        return image;
    }

    private static RgbaImage CreateChecker(int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                ((x + y) % 2 == 0 ? CheckerLight : CheckerDark).CopyTo(pixels, ((y * width) + x) * 4);
            }
        }

        return new RgbaImage(width, height, pixels);
    }

    private static byte[] Composite(RgbaImage source, RgbaImage background, int x, int y)
    {
        var offset = ((y * source.Width) + x) * 4;
        var alpha = source.Rgba[offset + 3] / 255.0;
        var result = new byte[4];
        for (var c = 0; c < 3; c++)
        {
            result[c] = (byte)Math.Round((source.Rgba[offset + c] * alpha) + (background.Rgba[offset + c] * (1 - alpha)));
        }

        result[3] = 255;
        return result;
    }

    private static bool Matches(RgbaImage image, int x, int y, byte[] expected) =>
        Near(image.Rgba.AsSpan(((y * image.Width) + x) * 4, 4).ToArray(), expected);

    // La tolérance absorbe l'arrondi de prémultiplication alpha de WPF.
    private static bool Near(byte[] left, byte[] right)
    {
        for (var c = 0; c < 4; c++)
        {
            if (Math.Abs(left[c] - right[c]) > Tolerance)
            {
                return false;
            }
        }

        return true;
    }
}