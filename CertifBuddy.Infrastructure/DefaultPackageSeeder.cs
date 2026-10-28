using CertifBuddy.Core;

namespace CertifBuddy.Infrastructure;

public sealed class DefaultPackageSeeder
{
    private readonly PackageImportFileReader _packageImportFileReader = new();

    public void SeedIfEmpty(LocalStore store, string packageDirectory)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(packageDirectory);

        if (store.GetPackages().Count > 0)
        {
            return;
        }

        if (!Directory.Exists(packageDirectory))
        {
            throw new DirectoryNotFoundException(
                $"Le dossier des paquets par défaut est introuvable : {packageDirectory}");
        }

        var packageFiles = Directory.GetFiles(packageDirectory, "*.json")
            .Order(StringComparer.Ordinal)
            .ToArray();
        if (packageFiles.Length == 0)
        {
            throw new InvalidOperationException(
                $"Aucun paquet par défaut n’a été trouvé dans : {packageDirectory}");
        }

        var importedAt = DateTimeOffset.UtcNow;
        var packages = packageFiles
            .Select(filePath => _packageImportFileReader.Read(filePath))
            .Select(package => package.CreateRecords(package.Title, importedAt))
            .ToArray();
        store.CreatePackages(packages);
    }
}
