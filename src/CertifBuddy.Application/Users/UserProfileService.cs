using CertifBuddy.Domain.Users;

namespace CertifBuddy.Application.Users;

public sealed class UserProfileService(
    IUserProfileRepository repository,
    TimeProvider timeProvider)
{
    public async Task<UserProfile> GetOrCreateAsync(
        string userId,
        string? acceptLanguage,
        CancellationToken cancellationToken)
    {
        var existing = await repository.GetByIdAsync(userId, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var now = timeProvider.GetUtcNow();
        var profile = new UserProfile(
            userId,
            null,
            GetInitialLanguage(acceptLanguage),
            now,
            now);

        await repository.AddAsync(profile, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return profile;
    }

    public async Task<UserProfile> UpdateAsync(
        string userId,
        string? displayName,
        string uiLanguage,
        CancellationToken cancellationToken)
    {
        var profile = await repository.GetByIdAsync(userId, cancellationToken);
        if (profile is null)
        {
            var now = timeProvider.GetUtcNow();
            profile = new UserProfile(userId, null, uiLanguage, now, now);
            await repository.AddAsync(profile, cancellationToken);
        }

        profile.Update(displayName, uiLanguage, timeProvider.GetUtcNow());
        await repository.SaveChangesAsync(cancellationToken);
        return profile;
    }

    private static string GetInitialLanguage(string? acceptLanguage)
    {
        var primaryLanguage = acceptLanguage?
            .Split(',', 2, StringSplitOptions.TrimEntries)[0]
            .Split(';', 2, StringSplitOptions.TrimEntries)[0];

        return primaryLanguage?.StartsWith("fr", StringComparison.OrdinalIgnoreCase) == true
            ? "fr"
            : "en";
    }
}
