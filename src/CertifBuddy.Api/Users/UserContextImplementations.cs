using CertifBuddy.Application.Users;

namespace CertifBuddy.Api.Users;

public sealed class DevelopmentCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public string? UserId
    {
        get
        {
            var value = httpContextAccessor.HttpContext?.Request.Headers["X-Demo-User-ID"].ToString().Trim();
            return IsValidUserId(value) ? value : null;
        }
    }

    private static bool IsValidUserId(string? value) =>
        !string.IsNullOrEmpty(value)
        && value.Length <= 128
        && value.All(character =>
            char.IsAsciiLetterOrDigit(character)
            || character is '.' or '_' or '@' or ':' or '-');
}

public sealed class UnauthenticatedCurrentUser : ICurrentUser
{
    public string? UserId => null;
}
