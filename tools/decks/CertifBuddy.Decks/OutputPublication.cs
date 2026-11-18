using CertifBuddy.Core;

namespace CertifBuddy.Decks;

internal static class OutputPublication
{
    public static void Write(IReadOnlyDictionary<string, byte[]> files, bool overwrite, Action<DeckDiagnostic> diagnostics)
    {
        var paths = files.Keys.ToArray();
        if (paths.Distinct(StringComparer.OrdinalIgnoreCase).Count() != paths.Length)
        {
            throw DeckDiagnostics.Invalid("USAGE_PATH_COLLISION", "Deux sorties désignent le même fichier.");
        }

        foreach (var path in paths)
        {
            CheckOutputPath(path);
            if (Directory.Exists(path) || File.Exists(path) && !overwrite)
            {
                throw DeckDiagnostics.Invalid("OUTPUT_EXISTS", $"La sortie existe déjà : {path}");
            }

            if (paths.Any(other => !string.Equals(path, other, StringComparison.OrdinalIgnoreCase)
                && other.StartsWith(path + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            {
                throw DeckDiagnostics.Invalid("USAGE_PATH_COLLISION", $"Une sortie est aussi le dossier d’une autre sortie : {path}");
            }
        }

        var pending = new List<PendingFile>();
        var createdDirectories = new List<string>();
        try
        {
            foreach (var (path, bytes) in files)
            {
                EnsureDirectory(Path.GetDirectoryName(path)!, createdDirectories);
                CheckOutputPath(path);
                var file = new PendingFile(path, path + "." + Guid.NewGuid().ToString("N") + ".tmp");
                pending.Add(file);
                using var stream = new FileStream(file.Temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            foreach (var file in pending)
            {
                CheckOutputPath(file.Path);
                if (File.Exists(file.Path))
                {
                    if (!overwrite)
                    {
                        throw DeckDiagnostics.Invalid("OUTPUT_EXISTS", $"La sortie existe déjà : {file.Path}");
                    }

                    var backup = file.Temporary + ".backup";
                    File.Move(file.Path, backup);
                    file.Backup = backup;
                }

                File.Move(file.Temporary, file.Path);
                file.Published = true;
            }
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Restore(pending, createdDirectories, failure);
            if (DeckDiagnostics.Get(failure) is null)
            {
                DeckDiagnostics.Attach(failure, new DeckDiagnostic("error", "OUTPUT_WRITE_FAILED", failure.Message));
            }
            throw;
        }

        foreach (var file in pending.Where(file => file.Backup is not null))
        {
            DeleteBackup(file.Backup!, diagnostics);
        }
    }

    internal static void Restore(IReadOnlyList<PendingFile> pending, IReadOnlyList<string> createdDirectories, Exception failure)
    {
        var errors = new List<Exception> { failure };
        foreach (var file in pending.Reverse())
        {
            try
            {
                if (file.Published)
                {
                    File.Delete(file.Path);
                }

                if (file.Backup is not null)
                {
                    File.Move(file.Backup, file.Path);
                }

                File.Delete(file.Temporary);
            }
            catch (Exception rollback) when (rollback is IOException or UnauthorizedAccessException)
            {
                errors.Add(new IOException($"Restauration impossible : {file.Path}. Sauvegarde : {file.Backup}", rollback));
            }
        }

        foreach (var directory in createdDirectories.Reverse())
        {
            try
            {
                Directory.Delete(directory);
            }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
                errors.Add(new IOException($"Nettoyage impossible : {directory}", cleanup));
            }
        }

        if (errors.Count > 1)
        {
            throw DeckDiagnostics.Attach(
                new AggregateException("La publication a échoué et sa restauration est incomplète.", errors),
                new DeckDiagnostic("error", "OUTPUT_RESTORE_FAILED",
                    "La publication a échoué et sa restauration est incomplète. "
                    + string.Join(" ", errors.Select(error => error.Message))));
        }
    }

    internal static void DeleteBackup(string path, Action<DeckDiagnostic> diagnostics)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
        {
            diagnostics(new DeckDiagnostic("warning", "OUTPUT_CLEANUP_WARNING",
                $"Sorties publiées, sauvegarde conservée : {path}. {cleanup.Message}"));
        }
    }

    private static void CheckOutputPath(string path)
    {
        try
        {
            LocalFilePaths.RejectLinks(path);
        }
        catch (InvalidDataException exception)
        {
            throw DeckDiagnostics.Attach(exception, new DeckDiagnostic("error", "OUTPUT_PATH_UNSAFE", exception.Message));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw DeckDiagnostics.Attach(exception, new DeckDiagnostic("error", "OUTPUT_WRITE_FAILED", exception.Message));
        }
    }

    private static void EnsureDirectory(string path, List<string> created)
    {
        if (Directory.Exists(path))
        {
            return;
        }

        EnsureDirectory(Path.GetDirectoryName(path)!, created);
        Directory.CreateDirectory(path);
        created.Add(path);
    }

    internal sealed class PendingFile(string path, string temporary)
    {
        public string Path { get; } = path;
        public string Temporary { get; } = temporary;
        public string? Backup { get; set; }
        public bool Published { get; set; }
    }
}
