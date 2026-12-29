using Microsoft.EntityFrameworkCore;
using Npgsql;
using PayCore.Domain.Merchants;
using PayCore.Infrastructure.Persistence;

namespace PayCore.Infrastructure.Merchants;

public class PostgresMerchantStore(PayCoreDbContext db) : IMerchantStore
{
    public Task<Membership?> FindMembershipAsync(Guid supabaseUserId, CancellationToken cancellationToken) =>
        (from user in db.MerchantUsers
         join merchant in db.Merchants on user.MerchantId equals merchant.Id
         where user.SupabaseUserId == supabaseUserId
         select new Membership(merchant.Id, merchant.Name, user.Role))
        .SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> TryCreateAsync(
        Merchant merchant, MerchantUser owner, CancellationToken cancellationToken)
    {
        db.Merchants.Add(merchant);
        db.MerchantUsers.Add(owner);

        try
        {
            // Both rows are written in one transaction, or neither is.
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
