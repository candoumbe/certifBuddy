using System.IO;
using System.Security.Cryptography;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CertifBuddy.AvatarAssets;

/// <summary>Image décodée en octets RGBA 8 bits non prémultipliés, indépendante de l'encodage PNG.</summary>
internal sealed class RgbaImage
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public RgbaImage(int width, int height, byte[] rgba)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (rgba.Length != width * height * 4)
        {
            throw new ArgumentException("La taille du tampon RGBA ne correspond pas aux dimensions.", nameof(rgba));
        }

        Width = width;
        Height = height;
        Rgba = rgba;
    }

    public int Width { get; }

    public int Height { get; }

    public byte[] Rgba { get; }

    public string Sha256() => Convert.ToHexStringLower(SHA256.HashData(Rgba));

    public RgbaImage Crop(int x, int y, int width, int height)
    {
        if (x < 0 || y < 0 || x + width > Width || y + height > Height)
        {
            throw new ArgumentOutOfRangeException(nameof(x), $"Rectangle {x},{y},{width}x{height} hors de l'image {Width}x{Height}.");
        }

        var result = new byte[width * height * 4];
        for (var row = 0; row < height; row++)
        {
            Buffer.BlockCopy(Rgba, ((y + row) * Width + x) * 4, result, row * width * 4, width * 4);
        }

        return new RgbaImage(width, height, result);
    }

    public static RgbaImage Load(string path)
    {
        using var stream = File.OpenRead(path);
        Span<byte> header = stackalloc byte[29];
        stream.ReadExactly(header);
        if (!header[..PngSignature.Length].SequenceEqual(PngSignature)
            || !header.Slice(12, 4).SequenceEqual("IHDR"u8)
            || header[24] != 8
            || header[25] != 6
            || header[28] != 0)
        {
            throw new InvalidDataException($"PNG RGBA 8 bits non entrelacé attendu : {path}.");
        }

        stream.Position = 0;
        var decoder = new PngBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        return FromBitmapSource(decoder.Frames[0]);
    }

    public static RgbaImage FromBitmapSource(BitmapSource source)
    {
        var bgra = source.Format == PixelFormats.Bgra32
            ? source
            : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        var width = bgra.PixelWidth;
        var height = bgra.PixelHeight;
        var pixels = new byte[width * height * 4];
        bgra.CopyPixels(pixels, width * 4, 0);
        SwapRedBlue(pixels);
        return new RgbaImage(width, height, pixels);
    }

    public BitmapSource ToBitmapSource()
    {
        var bgra = (byte[])Rgba.Clone();
        SwapRedBlue(bgra);
        var bitmap = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Bgra32, null, bgra, Width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    public void SavePng(string path)
    {
        var encoder = new PngBitmapEncoder { Interlace = PngInterlaceOption.Off };
        encoder.Frames.Add(BitmapFrame.Create(ToBitmapSource()));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static void SwapRedBlue(byte[] pixels)
    {
        for (var i = 0; i < pixels.Length; i += 4)
        {
            (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
        }
    }
}
