using CertifBuddy.Application.Users;

namespace CertifBuddy.Api.Users;

public sealed class AuthenticatedCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public string? UserId
    {
        get
        {
            var user = httpContextAccessor.HttpContext?.User;
            return user?.Identity?.IsAuthenticated == true
                && Guid.TryParseExact(user.FindFirst("tid")?.Value, "D", out var tenantId)
                && Guid.TryParseExact(user.FindFirst("oid")?.Value, "D", out var objectId)
                    ? $"{tenantId:D}:{objectId:D}"
                    : null;
        }
    }
}
