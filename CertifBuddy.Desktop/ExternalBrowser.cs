using System.Diagnostics;

namespace CertifBuddy.Desktop;

internal static class ExternalBrowser
{
    internal static bool IsWebUri(Uri uri) =>
        uri.IsAbsoluteUri
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    internal static void Open(Uri uri)
    {
        if (!IsWebUri(uri))
        {
            throw new ArgumentException("Only absolute HTTP and HTTPS links can be opened.", nameof(uri));
        }

        using var process = Process.Start(new ProcessStartInfo(uri.AbsoluteUri)
        {
            UseShellExecute = true
        });
    }
}
