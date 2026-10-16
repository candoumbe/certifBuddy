using CertifBuddy.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace CertifBuddy.Infrastructure.Users;

public sealed class UserDataContext(DbContextOptions<UserDataContext> options) : DbContext(options)
{
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();

    public DbSet<PersonalDeckStorage> PersonalDecks => Set<PersonalDeckStorage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var account = modelBuilder.Entity<UserAccount>();
        account.HasKey(item => item.UserId);
        account.Property(item => item.UserId).HasMaxLength(128);

        var profile = modelBuilder.Entity<UserProfile>();
        profile.HasKey(userProfile => userProfile.UserId);
        profile.Property(userProfile => userProfile.UserId).HasMaxLength(128);
        profile.Property(userProfile => userProfile.DisplayName).HasMaxLength(100);
        profile.Property(userProfile => userProfile.UiLanguage).HasMaxLength(2).IsRequired();

        var deck = modelBuilder.Entity<PersonalDeckStorage>();
        deck.HasKey(personalDeck => personalDeck.Id);
        deck.HasIndex(personalDeck => new { personalDeck.OwnerId, personalDeck.UpdatedAtUtc });
        deck.Property(personalDeck => personalDeck.OwnerId).HasMaxLength(128).IsRequired();
        deck.Property(personalDeck => personalDeck.Title).HasMaxLength(200).IsRequired();
        deck.Property(personalDeck => personalDeck.Status).HasMaxLength(16).IsRequired();
        deck.Property(personalDeck => personalDeck.CardsJson).IsRequired();
    }
}
