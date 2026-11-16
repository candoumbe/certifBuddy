using CertifBuddy.Core;

namespace CertifBuddy.Infrastructure;

public sealed class PackageImportFileReader
{
    public ImportedPackage Read(string filePath, string uiLanguage = "fr")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (uiLanguage is not ("fr" or "en"))
        {
            throw new ArgumentOutOfRangeException(nameof(uiLanguage));
        }

        if (!string.Equals(Path.GetExtension(filePath), ".bdeck", StringComparison.OrdinalIgnoreCase))
        {
            throw new PackageImportException(UiText.Get("DeckCompiledOnly", uiLanguage));
        }

        try
        {
            using var stream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);
            if (stream.Length > DeckV2Parser.MaximumCompiledSizeBytes)
            {
                throw FileTooLarge(uiLanguage);
            }

            var bytes = new byte[DeckV2Parser.MaximumCompiledSizeBytes + 1];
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

            if (bytesRead > DeckV2Parser.MaximumCompiledSizeBytes)
            {
                throw FileTooLarge(uiLanguage);
            }

            var fileContents = bytes.AsSpan(0, bytesRead);
            try
            {
                return ImportedPackage.FromDeckV2(BdeckSerializer.Read(fileContents));
            }
            catch (InvalidDataException exception)
            {
                throw new PackageImportException(
                    UiText.Format("DeckFileInvalid", uiLanguage, exception.Message),
                    exception);
            }
        }
        catch (PackageImportException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            throw new PackageImportException(
                UiText.Format("ParserFileUnreadable", uiLanguage, filePath),
                exception);
        }
    }

    private static PackageImportException FileTooLarge(string uiLanguage)
    {
        return new PackageImportException(
            UiText.Format(
                "ParserFileTooLarge",
                uiLanguage,
                DeckV2Parser.MaximumCompiledSizeBytes / 1024 / 1024));
    }
}
