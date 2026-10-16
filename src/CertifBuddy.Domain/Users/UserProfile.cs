namespace CertifBuddy.Domain.Users;

public sealed class UserProfile
{
    private UserProfile()
    {
    }

    public UserProfile(
        string userId,
        string? displayName,
        string uiLanguage,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc)
    {
        UserId = userId;
        DisplayName = displayName;
        UiLanguage = uiLanguage;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = updatedAtUtc;
    }

    public string UserId { get; private set; } = string.Empty;

    public string? DisplayName { get; private set; }

    public string UiLanguage { get; private set; } = "en";

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public void Update(string? displayName, string uiLanguage, DateTimeOffset updatedAtUtc)
    {
        DisplayName = displayName;
        UiLanguage = uiLanguage;
        UpdatedAtUtc = updatedAtUtc;
    }
}
