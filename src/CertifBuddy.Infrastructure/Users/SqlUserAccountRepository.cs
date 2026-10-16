using CertifBuddy.Application.Users;
using CertifBuddy.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;

namespace CertifBuddy.Infrastructure.Users;

public sealed class SqlUserAccountRepository(
    UserDataContext context, TimeProvider timeProvider) : IUserAccountRepository
{
    public async Task<bool> IsActiveOrRegisterAsync(string userId, CancellationToken cancellationToken)
    {
        var account = await context.UserAccounts.AsNoTracking()
            .SingleOrDefaultAsync(item => item.UserId == userId, cancellationToken);
        if (account is not null)
        {
            return account.IsActive;
        }

        account = new UserAccount(userId, timeProvider.GetUtcNow());
        context.UserAccounts.Add(account);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqliteException { SqliteExtendedErrorCode: 1555 or 2067 })
        {
            // A concurrent first request may have registered the same account.
            context.Entry(account).State = EntityState.Detached;
            var concurrentAccount = await context.UserAccounts.AsNoTracking()
                .SingleOrDefaultAsync(item => item.UserId == userId, cancellationToken);
            if (concurrentAccount is null)
            {
                throw;
            }
            return concurrentAccount.IsActive;
        }
        return account.IsActive;
    }
}
