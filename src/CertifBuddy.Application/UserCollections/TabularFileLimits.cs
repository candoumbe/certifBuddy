namespace CertifBuddy.Application.UserCollections;

internal static class TabularFileLimits
{
    public const int MaximumFileBytes = 20 * 1024 * 1024;
    public const int MaximumRows = 2_000;
    public const int MaximumPreviewRows = 10;
    public const int MaximumColumns = 1_024;
    public const int MaximumHeaderRowNumber = 10_000;
    public const long MaximumExpandedXlsxBytes = 100 * 1024 * 1024;
    public const int MaximumXlsxEntries = 5_000;

    public static byte[] ReadBounded(Stream stream)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];

        while (true)
        {
            var read = stream.Read(chunk, 0, chunk.Length);
            if (read == 0)
            {
                break;
            }

            if (buffer.Length + read > MaximumFileBytes)
            {
                throw new TabularFileException(
                    "file_too_large",
                    $"The file must not exceed {MaximumFileBytes} bytes.");
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}

internal sealed class TabularFileException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
