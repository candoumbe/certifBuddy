using CertifBuddy.Core;

namespace CertifBuddy.Infrastructure;

public sealed class PackageImportFileReader
{
    private readonly PackageImportParser _parser = new();

    public ImportedPackage Read(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        try
        {
            using var stream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);
            if (stream.Length > PackageImportParser.MaximumFileSizeBytes)
            {
                throw FileTooLarge();
            }

            var bytes = new byte[PackageImportParser.MaximumFileSizeBytes + 1];
            var bytesRead = 0;
            while (bytesRead < bytes.Length)
            {
                var currentRead = stream.Read(bytes.AsSpan(bytesRead));
                if (currentRead == 0)
                {
                    break;
                }

                bytesRead += currentRead;
            }

            if (bytesRead > PackageImportParser.MaximumFileSizeBytes)
            {
                throw FileTooLarge();
            }

            return _parser.Parse(bytes.AsSpan(0, bytesRead));
        }
        catch (PackageImportException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            throw new PackageImportException(
                $"Le fichier « {filePath} » n’a pas pu être lu.",
                exception);
        }
    }

    private static PackageImportException FileTooLarge()
    {
        return new PackageImportException(
            $"Le fichier dépasse la limite de {PackageImportParser.MaximumFileSizeBytes / 1024 / 1024} Mio.");
    }
}
