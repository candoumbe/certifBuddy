using CertifBuddy.Application.Catalog;
using CertifBuddy.Domain.Certifications;

namespace CertifBuddy.Infrastructure.Catalog;

public sealed class InMemoryCertificationRepository : ICertificationRepository
{
    private static readonly IReadOnlyList<Certification> Certifications =
        Array.AsReadOnly<Certification>(
        [
            new("cert-az900", "Microsoft", "AZ-900", "Azure Fundamentals", "2025", "en", "active"),
            new("cert-az104", "Microsoft", "AZ-104", "Azure Administrator Associate", "2025", "en", "active"),
            new("cert-az204", "Microsoft", "AZ-204", "Azure Developer Associate", "2025", "en", "active"),
            new("cert-az305", "Microsoft", "AZ-305", "Azure Solutions Architect Expert", "2025", "en", "active"),
            new("cert-saa-c03", "AWS", "SAA-C03", "Solutions Architect - Associate", "2025", "en", "active"),
            new("cert-itil4", "PeopleCert", "ITIL-4-FND", "ITIL 4 Foundation", "2024", "fr", "outdated")
        ]);

    public IReadOnlyList<Certification> GetAll() => Certifications;
}
