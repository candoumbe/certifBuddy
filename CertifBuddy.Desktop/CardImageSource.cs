using System.IO;
using System.Windows.Media.Imaging;

namespace CertifBuddy.Desktop;

internal static class CardImageSource
{
    public static BitmapImage Load(byte[] imageData)
    {
        ArgumentNullException.ThrowIfNull(imageData);
        try
        {
            using var stream = new MemoryStream(imageData, writable: false);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 1000;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception exception) when (
            exception is FileFormatException
                or NotSupportedException
                or InvalidOperationException)
        {
            throw new InvalidDataException("The question image could not be decoded.", exception);
        }
    }
}
