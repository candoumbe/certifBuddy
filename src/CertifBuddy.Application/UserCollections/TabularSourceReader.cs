namespace CertifBuddy.Application.UserCollections;

public sealed class TabularSourceReader
{
    private readonly CsvTableReader _csvReader = new();
    private readonly XlsxTableReader _xlsxReader = new();

    public TabularTable Read(
        Stream stream,
        string fileName,
        TabularImportOptions options,
        CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(fileName);
        return extension.ToLowerInvariant() switch
        {
            ".csv" => _csvReader.Read(stream, options, cancellationToken),
            ".xlsx" => _xlsxReader.Read(stream, options, cancellationToken),
            _ => new TabularTable(
                "unknown",
                [],
                null,
                options.HeaderRowNumber,
                [],
                [],
                [
                    new TabularImportError(
                        "$file",
                        "unsupported_file_type",
                        "Only UTF-8 CSV and XLSX files are supported.")
                ])
        };
    }
}
