namespace CertifBuddy.Application.Users;

public interface IUserAccountRepository
{
    Task<bool> IsActiveOrRegisterAsync(string userId, CancellationToken cancellationToken);
}
