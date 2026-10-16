namespace CertifBuddy.Api.Authentication;

public sealed class EntraAuthenticationOptions
{
    public string TenantId { get; set; } = "";
    public string ApiClientId { get; set; } = "";
    public string PortalClientId { get; set; } = "";
    public string RequiredScope { get; set; } = "access_as_user";

    public bool IsConfigured =>
        IsIdentifier(TenantId) && IsIdentifier(ApiClientId) && IsIdentifier(PortalClientId)
        && !string.Equals(ApiClientId, PortalClientId, StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(RequiredScope)
        && !RequiredScope.Any(char.IsWhiteSpace)
        && !RequiredScope.Contains('/');

    public string Authority => $"https://login.microsoftonline.com/{TenantId}";
    public string Issuer => $"{Authority}/v2.0";
    public string ApiScope => $"api://{ApiClientId}/{RequiredScope}";

    private static bool IsIdentifier(string value) =>
        Guid.TryParseExact(value, "D", out var identifier) && identifier != Guid.Empty;
}
