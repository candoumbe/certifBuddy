namespace CertifBuddy.Domain.Certifications;

public sealed record Certification(
    string Id,
    string Provider,
    string Code,
    string Title,
    string VersionLabel,
    string Language,
    string Status);
