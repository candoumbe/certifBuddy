using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace CertifBuddy.Desktop;

public partial class ImagePreviewWindow : Window
{
    private const double MaxImageWidth = 1100;
    private const double MaxImageHeight = 800;
    private const double WindowWidthOverhead = 88;
    private const double WindowHeightOverhead = 128;

    public ImagePreviewWindow(ImageSource imageSource)
    {
        ArgumentNullException.ThrowIfNull(imageSource);
        InitializeComponent();
        PreviewImage.Source = imageSource;
        SetInitialSize(imageSource);
    }

    private void SetInitialSize(ImageSource imageSource)
    {
        var imageWidth = imageSource.Width;
        var imageHeight = imageSource.Height;
        if (imageWidth <= 0 || imageHeight <= 0)
        {
            throw new ArgumentException("The image must have non-zero dimensions.", nameof(imageSource));
        }

        var workArea = SystemParameters.WorkArea;
        var maxWidth = Math.Min(MaxImageWidth, Math.Max(1, workArea.Width - WindowWidthOverhead));
        var maxHeight = Math.Min(MaxImageHeight, Math.Max(1, workArea.Height - WindowHeightOverhead));
        var scale = Math.Min(maxWidth / imageWidth, maxHeight / imageHeight);
        var imageDisplayWidth = imageWidth * scale;
        var imageDisplayHeight = imageHeight * scale;

        PreviewImageViewport.Width = imageDisplayWidth + 24;
        PreviewImageViewport.Height = imageDisplayHeight + 24;
        Width = imageDisplayWidth + WindowWidthOverhead;
        Height = imageDisplayHeight + WindowHeightOverhead;
    }

    private void ClosePreview_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
        }
    }
}
