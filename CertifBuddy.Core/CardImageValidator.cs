using System.Drawing;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace CertifBuddy.Core;

public static class CardImageValidator
{
    public const int MaximumImageSizeBytes = 4 * 1024 * 1024;
    public const long MaximumImagePixelCount = 16_000_000;

    private static readonly byte[] PngSignature =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static string? GetValidationError(byte[] imageData) => GetValidationDiagnostic(imageData)?.Message;

    public static DeckDiagnostic? GetValidationDiagnostic(byte[] imageData)
    {
        ArgumentNullException.ThrowIfNull(imageData);
        if (imageData.Length is 0 or > MaximumImageSizeBytes)
        {
            return Error("IMAGE_SIZE_INVALID", "ParserImageSize");
        }

        var isPng = imageData.AsSpan().StartsWith(PngSignature);
        var isJpeg = imageData.Length >= 3
            && imageData[0] == 0xFF
            && imageData[1] == 0xD8
            && imageData[2] == 0xFF;
        if (!isPng && !isJpeg)
        {
            return Error("IMAGE_FORMAT_UNSUPPORTED", "ParserImageFormat");
        }

        if (!OperatingSystem.IsWindows())
        {
            return Error("IMAGE_DECODER_UNAVAILABLE", "ParserImageDecoderUnavailable");
        }

        return ValidateDecodedImage(imageData);
    }

    [SupportedOSPlatform("windows")]
    private static DeckDiagnostic? ValidateDecodedImage(byte[] imageData)
    {
        try
        {
            using var stream = new MemoryStream(imageData, writable: false);
            using var image = Image.FromStream(
                stream,
                useEmbeddedColorManagement: false,
                validateImageData: false);
            if ((long)image.Width * image.Height > MaximumImagePixelCount)
            {
                return Error("IMAGE_SIZE_INVALID", "ParserImagePixelCount");
            }

            stream.Position = 0;
            using var validatedImage = Image.FromStream(
                stream,
                useEmbeddedColorManagement: false,
                validateImageData: true);
            using var decoded = new Bitmap(validatedImage);
            _ = decoded.GetPixel(decoded.Width - 1, decoded.Height - 1);
            return null;
        }
        catch (Exception exception) when (ClassifyDecoderFailure(exception) is { } diagnostic)
        {
            return diagnostic;
        }
    }

    internal static DeckDiagnostic? ClassifyDecoderFailure(Exception exception) => exception switch
    {
        DllNotFoundException or PlatformNotSupportedException
            or TypeInitializationException { InnerException: DllNotFoundException or PlatformNotSupportedException } =>
                Error("IMAGE_DECODER_UNAVAILABLE", "ParserImageDecoderUnavailable"),
        ArgumentException or ExternalException or IOException or NotSupportedException or OutOfMemoryException =>
            Error("IMAGE_INVALID", "ParserImageFormat"),
        _ => null
    };

    private static DeckDiagnostic Error(string code, string textKey) => new("error", code, UiText.Get(textKey));
}
