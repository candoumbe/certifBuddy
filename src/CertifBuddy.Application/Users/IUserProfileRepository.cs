using CertifBuddy.Domain.Users;

namespace CertifBuddy.Application.Users;

public interface IUserProfileRepository
{
    Task<UserProfile?> GetByIdAsync(string userId, CancellationToken cancellationToken);

    Task AddAsync(UserProfile profile, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
