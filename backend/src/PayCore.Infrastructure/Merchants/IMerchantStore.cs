using PayCore.Domain.Merchants;

namespace PayCore.Infrastructure.Merchants;

public record Membership(Guid MerchantId, string MerchantName, MerchantRole Role);

public interface IMerchantStore
{
    Task<Membership?> FindMembershipAsync(Guid supabaseUserId, CancellationToken cancellationToken);

    /// <summary>
    /// Saves a merchant and its first member together. Returns false, saving
    /// neither, when the user already belongs to a merchant.
    /// </summary>
    Task<bool> TryCreateAsync(Merchant merchant, MerchantUser owner, CancellationToken cancellationToken);
}
