namespace CertifBuddy.Core;

public static class LocalFilePaths
{
    public static void RejectLinks(string path)
    {
        var current = Path.GetFullPath(path);
        while (current is not null)
        {
            if (Path.Exists(current)
                && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
            {
                throw DeckDiagnostics.Invalid("IMAGE_LINK_FORBIDDEN", $"Les liens symboliques et jonctions sont interdits : {current}");
            }

            current = Path.GetDirectoryName(current);
        }
    }

    public static byte[] ReadAllBytes(string path, int maximumBytes, string sizeDiagnosticCode = "INPUT_READ_FAILED")
    {
        RejectLinks(path);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length > maximumBytes)
        {
            throw DeckDiagnostics.Invalid(sizeDiagnosticCode, $"Le fichier « {path} » dépasse {maximumBytes} octets.");
        }

        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1)
        {
            throw DeckDiagnostics.Invalid("INPUT_READ_FAILED", $"Le fichier « {path} » a changé pendant sa lecture.");
        }

        return bytes;
    }
}
