namespace CertifBuddy.Infrastructure.Users;

public sealed class PersonalDeckStorage
{
    public Guid Id { get; set; }

    public string OwnerId { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public int CardCount { get; set; }

    public string CardsJson { get; set; } = "[]";

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
