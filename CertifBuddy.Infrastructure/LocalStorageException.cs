namespace CertifBuddy.Infrastructure;

public sealed class LocalStorageException : Exception
{
    public LocalStorageException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
