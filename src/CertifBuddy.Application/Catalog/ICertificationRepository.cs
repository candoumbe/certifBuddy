using CertifBuddy.Domain.Certifications;

namespace CertifBuddy.Application.Catalog;

public interface ICertificationRepository
{
    IReadOnlyList<Certification> GetAll();
}
