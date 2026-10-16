namespace CertifBuddy.Domain.Users;

public sealed class UserAccount
{
    private UserAccount() { }

    public UserAccount(string userId, DateTimeOffset createdAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        UserId = userId;
        CreatedAtUtc = createdAtUtc;
    }

    public string UserId { get; private set; } = "";
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public void Disable() => IsActive = false;
}
