using System.Text;

namespace CertifBuddy.Core;

public sealed record ImportedCard(
    string Question,
    string Answer,
    string? Explanation,
    string? Language,
    IReadOnlyList<string> Tags)
{
    public string TagsDisplay => string.Join(", ", Tags);
}

public sealed record PackageImportRecords(
    PackageRecord Package,
    IReadOnlyList<CardRecord> Cards,
    DateTimeOffset ImportedAt);

public sealed record ImportedPackage(
    string Title,
    IReadOnlyList<ImportedCard> Cards)
{
    public PackageImportRecords CreateRecords(
        string packageName,
        DateTimeOffset importedAt)
    {
        ArgumentNullException.ThrowIfNull(packageName);
        var normalizedName = packageName.Trim();
        var characterCount = CountCharacters(normalizedName);
        if (characterCount is < 1 or > 100)
        {
            throw new ArgumentException(
                "Le nom du paquet doit contenir entre 1 et 100 caractères.",
                nameof(packageName));
        }

        var packageId = Guid.NewGuid().ToString("D");
        var package = new PackageRecord(
            packageId,
            normalizedName,
            importedAt,
            importedAt);
        var cards = Cards
            .Select((card, position) => new CardRecord(
                Guid.NewGuid().ToString("D"),
                packageId,
                position,
                card.Question,
                card.Answer,
                card.Explanation,
                card.Language,
                importedAt,
                card.Tags))
            .ToArray();

        return new PackageImportRecords(package, cards, importedAt);
    }

    private static int CountCharacters(string value)
    {
        var count = 0;
        foreach (var _ in value.EnumerateRunes())
        {
            count++;
        }

        return count;
    }
}
