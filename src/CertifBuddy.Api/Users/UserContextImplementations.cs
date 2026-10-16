using CertifBuddy.Application.Users;
using CertifBuddy.Api.Authentication;

namespace CertifBuddy.Api.Users;

public sealed class AuthenticatedCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public string? UserId
    {
        get
        {
            var user = httpContextAccessor.HttpContext?.User;
            var subject = user?.FindFirst("sub")?.Value;
            return user?.Identity?.IsAuthenticated == true
                && ClerkAuthenticationOptions.IsValidSubject(subject)
                    ? $"clerk:{subject}"
                    : null;
        }
    }
}
