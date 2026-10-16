using CertifBuddy.Application.Users;
using CertifBuddy.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace CertifBuddy.Infrastructure.Users;

public sealed class SqlUserProfileRepository(UserDataContext context) : IUserProfileRepository
{
    public Task<UserProfile?> GetByIdAsync(string userId, CancellationToken cancellationToken) =>
        context.UserProfiles.SingleOrDefaultAsync(
            profile => profile.UserId == userId,
            cancellationToken);

    public async Task AddAsync(UserProfile profile, CancellationToken cancellationToken) =>
        await context.UserProfiles.AddAsync(profile, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        context.SaveChangesAsync(cancellationToken);
}
