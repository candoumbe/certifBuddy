using CertifBuddy.Application.Users;
using CertifBuddy.Domain.Users;
using CertifBuddy.Infrastructure.Users;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CertifBuddy.Api.Tests;

public sealed class UserProfileServiceTests
{
    [Fact]
    public async Task GetOrCreateAsyncCreatesFrenchProfileFromPreferredLanguage()
    {
        var timestamp = new DateTimeOffset(2026, 10, 15, 12, 0, 0, TimeSpan.Zero);
        var repository = new InMemoryUserProfileRepository();
        var service = new UserProfileService(repository, new FixedTimeProvider(timestamp));

        var profile = await service.GetOrCreateAsync("user-a", "fr-CA,fr;q=0.9,en;q=0.8", default);

        Assert.Equal("user-a", profile.UserId);
        Assert.Equal("fr", profile.UiLanguage);
        Assert.Null(profile.DisplayName);
        Assert.Equal(timestamp, profile.CreatedAtUtc);
        Assert.Equal(timestamp, profile.UpdatedAtUtc);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async Task GetOrCreateAsyncDefaultsToEnglishAndKeepsSavedPreference()
    {
        var repository = new InMemoryUserProfileRepository();
        var service = new UserProfileService(
            repository,
            new FixedTimeProvider(new DateTimeOffset(2026, 10, 15, 12, 0, 0, TimeSpan.Zero)));

        var created = await service.GetOrCreateAsync("user-a", "en-US,fr;q=0.9", default);
        var loaded = await service.GetOrCreateAsync("user-a", "fr-FR", default);

        Assert.Equal("en", created.UiLanguage);
        Assert.Same(created, loaded);
        Assert.Equal("en", loaded.UiLanguage);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async Task UpdateAsyncPersistsProfileAcrossDatabaseContexts()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<UserDataContext>()
            .UseSqlite(connection)
            .Options;
        var createdAt = new DateTimeOffset(2026, 10, 15, 12, 0, 0, TimeSpan.Zero);
        var updatedAt = createdAt.AddMinutes(5);

        await using (var context = new UserDataContext(options))
        {
            await context.Database.MigrateAsync();
            var repository = new SqlUserProfileRepository(context);
            var service = new UserProfileService(repository, new FixedTimeProvider(createdAt));
            await service.GetOrCreateAsync("user-a", "fr-FR", default);
        }

        await using (var context = new UserDataContext(options))
        {
            var repository = new SqlUserProfileRepository(context);
            var service = new UserProfileService(repository, new FixedTimeProvider(updatedAt));
            await service.UpdateAsync("user-a", "Jean", "fr", default);
        }

        await using (var context = new UserDataContext(options))
        {
            var repository = new SqlUserProfileRepository(context);
            var service = new UserProfileService(repository, new FixedTimeProvider(updatedAt.AddMinutes(5)));

            var profile = await service.GetOrCreateAsync("user-a", "en-US", default);

            Assert.Equal("user-a", profile.UserId);
            Assert.Equal("Jean", profile.DisplayName);
            Assert.Equal("fr", profile.UiLanguage);
            Assert.Equal(createdAt, profile.CreatedAtUtc);
            Assert.Equal(updatedAt, profile.UpdatedAtUtc);
        }
    }

    private sealed class InMemoryUserProfileRepository : IUserProfileRepository
    {
        private readonly Dictionary<string, UserProfile> _profiles = new(StringComparer.Ordinal);

        public int SaveCount { get; private set; }

        public Task<UserProfile?> GetByIdAsync(string userId, CancellationToken cancellationToken)
        {
            _profiles.TryGetValue(userId, out var profile);
            return Task.FromResult(profile);
        }

        public Task AddAsync(UserProfile profile, CancellationToken cancellationToken)
        {
            _profiles.Add(profile.UserId, profile);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
