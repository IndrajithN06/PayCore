namespace PayCore.Domain.Merchants;

/// <summary>
/// Links a signed-in person to a merchant. The person is identified only by the
/// id the authentication provider gives them; no credentials are kept here.
/// </summary>
public class MerchantUser
{
    private MerchantUser(Guid merchantId, Guid supabaseUserId, MerchantRole role, DateTimeOffset createdAt)
    {
        Id = Guid.CreateVersion7();
        MerchantId = merchantId;
        SupabaseUserId = supabaseUserId;
        Role = role;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public Guid MerchantId { get; private set; }

    public Guid SupabaseUserId { get; private set; }

    public MerchantRole Role { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static MerchantUser Create(Guid merchantId, Guid supabaseUserId, MerchantRole role, DateTimeOffset createdAt)
    {
        if (merchantId == Guid.Empty || supabaseUserId == Guid.Empty)
        {
            throw new ArgumentException("Merchant id and user id are required.");
        }

        return new MerchantUser(merchantId, supabaseUserId, role, createdAt);
    }
}
