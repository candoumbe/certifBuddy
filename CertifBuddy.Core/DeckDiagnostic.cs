namespace CertifBuddy.Core;

public sealed record DeckDiagnostic(
    string Severity,
    string Code,
    string Message,
    string? Path = null,
    int? Line = null,
    int? Column = null,
    DeckDiagnosticCard? Card = null);

public sealed record DeckDiagnosticCard(int Index, string? Uid);

public static class DeckDiagnostics
{
    private const string DataKey = "CertifBuddy.DeckDiagnostic";

    public static DeckDiagnostic? Get(Exception exception) => exception.Data[DataKey] as DeckDiagnostic;

    // Keep existing exception types, including sealed InvalidDataException, for application callers.
    public static T Attach<T>(T exception, DeckDiagnostic diagnostic) where T : Exception
    {
        exception.Data[DataKey] = diagnostic;
        return exception;
    }

    public static InvalidDataException Invalid(string code, string message, string? path = null) =>
        Attach(new InvalidDataException(path is null ? message : $"{path}: {message}"),
            new DeckDiagnostic("error", code, message, path));
}
