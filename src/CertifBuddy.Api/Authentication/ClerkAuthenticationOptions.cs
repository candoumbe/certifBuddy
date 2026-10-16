namespace CertifBuddy.Api.Authentication;

public sealed class ClerkAuthenticationOptions
{
    public string Issuer { get; set; } = "";
    public string PublishableKey { get; set; } = "";
    public string Audience { get; set; } = "certif-buddy-api";
    public string JwtTemplate { get; set; } = "certif-buddy-api";
    public string AuthorizedParties { get; set; } = "";

    public bool IsConfigured =>
        IsIssuer(Issuer)
        && IsPublishableKey(PublishableKey)
        && IsSettingIdentifier(Audience)
        && IsSettingIdentifier(JwtTemplate)
        && GetAuthorizedParties().Count > 0;

    public string JwksUri => $"{Issuer.TrimEnd('/')}/.well-known/jwks.json";

    public IReadOnlySet<string> GetAuthorizedParties() =>
        AuthorizedParties
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(NormalizeOrigin)
            .Where(origin => origin is not null)
            .Select(origin => origin!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public bool IsAuthorizedParty(string? party) =>
        party is not null && GetAuthorizedParties().Contains(NormalizeOrigin(party) ?? "");

    public static bool IsValidSubject(string? subject) =>
        subject is { Length: > 5 and <= 128 }
        && subject.StartsWith("user_", StringComparison.Ordinal)
        && subject.AsSpan(5).IndexOfAnyExcept(
            "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_-") < 0;

    private static bool IsIssuer(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.AbsolutePath == "/"
        && string.IsNullOrEmpty(uri.Query)
        && string.IsNullOrEmpty(uri.Fragment);

    private static bool IsPublishableKey(string value) =>
        (value.StartsWith("pk_test_", StringComparison.Ordinal)
            || value.StartsWith("pk_live_", StringComparison.Ordinal))
        && value.Length > 16
        && !value.Any(char.IsWhiteSpace);

    private static bool IsSettingIdentifier(string value) =>
        value.Length is > 0 and <= 128
        && value.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.' or ':');

    private static string? NormalizeOrigin(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && !uri.IsLoopback)
            || uri.AbsolutePath != "/"
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment))
        {
            return null;
        }

        return uri.GetLeftPart(UriPartial.Authority);
    }
}
