using CertifBuddy.Domain.Certifications;

namespace CertifBuddy.Application.Catalog;

public sealed class CertificationCatalog(ICertificationRepository repository)
{
    public IReadOnlyList<Certification> Search(
        string? search,
        string? provider,
        string? language,
        string? status)
    {
        IEnumerable<Certification> results = repository.GetAll();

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
