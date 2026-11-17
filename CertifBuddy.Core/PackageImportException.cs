namespace CertifBuddy.Core;

public sealed class PackageImportException : Exception
{
    public PackageImportException(string message)
        : base(message)
    {
        DeckDiagnostics.Attach(this, new DeckDiagnostic("error", "LEGACY_JSON_INVALID", message));
    }

    public PackageImportException(string message, Exception innerException)
        : base(message, innerException)
    {
        DeckDiagnostics.Attach(this, DeckDiagnostics.Get(innerException) is { } diagnostic
            ? diagnostic with { Message = message }
            : new DeckDiagnostic("error", "LEGACY_JSON_INVALID", message));
    }
}
