namespace CertifBuddy.Api.Catalog;

public sealed class CertificationCatalog
{
    private static readonly Certification[] Certifications =
    [
        new("cert-az900", "Microsoft", "AZ-900", "Azure Fundamentals", "2025", "en", "active"),
        new("cert-az104", "Microsoft", "AZ-104", "Azure Administrator Associate", "2025", "en", "active"),
        new("cert-az204", "Microsoft", "AZ-204", "Azure Developer Associate", "2025", "en", "active"),
        new("cert-az305", "Microsoft", "AZ-305", "Azure Solutions Architect Expert", "2025", "en", "active"),
        new("cert-saa-c03", "AWS", "SAA-C03", "Solutions Architect - Associate", "2025", "en", "active"),
        new("cert-itil4", "PeopleCert", "ITIL-4-FND", "ITIL 4 Foundation", "2024", "fr", "outdated")
    ];

    public IReadOnlyList<Certification> Search(
        string? search,
        string? provider,
        string? language,
        string? status)
    {
        IEnumerable<Certification> results = Certifications;

        if (!string.IsNullOrWhiteSpace(search))
        {
            results = results.Where(certification =>
                Contains(certification.Code, search)
                || Contains(certification.Title, search)
                || Contains(certification.Provider, search)
                || Contains(certification.VersionLabel, search));
        }

        if (!string.IsNullOrWhiteSpace(provider))
        {
            results = results.Where(certification =>
                string.Equals(certification.Provider, provider.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(language))
        {
            results = results.Where(certification =>
                string.Equals(certification.Language, language.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            results = results.Where(certification =>
                string.Equals(certification.Status, status.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        return results
            .OrderBy(certification => certification.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(certification => certification.Code, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static bool IsSupportedLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language)
        || string.Equals(language.Trim(), "fr", StringComparison.OrdinalIgnoreCase)
        || string.Equals(language.Trim(), "en", StringComparison.OrdinalIgnoreCase);

    public static bool IsSupportedStatus(string? status) =>
        string.IsNullOrWhiteSpace(status)
        || string.Equals(status.Trim(), "active", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status.Trim(), "outdated", StringComparison.OrdinalIgnoreCase);

    private static bool Contains(string value, string search) =>
        value.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase);
}
