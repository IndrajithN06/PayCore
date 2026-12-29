using System.Security.Claims;
using PayCore.Infrastructure.Merchants;

namespace PayCore.Api.Auth;

/// <summary>
/// Who is calling and which merchant they belong to. Both come from the verified
/// token and our own database, never from anything the browser chooses.
/// </summary>
public class CurrentMerchant(IHttpContextAccessor http, IMerchantStore merchants)
{
    private Task<Membership?>? _membership;

    public Guid UserId =>
        Guid.TryParse(http.HttpContext?.User.FindFirstValue("sub"), out var id)
            ? id
            : throw new InvalidOperationException("There is no signed-in user.");

    /// <summary>Looked up once per request.</summary>
    public Task<Membership?> FindAsync() =>
        _membership ??= merchants.FindMembershipAsync(UserId, http.HttpContext!.RequestAborted);

    /// <summary>For endpoints that a policy has already limited to members.</summary>
    public async Task<Guid> RequireIdAsync() =>
        (await FindAsync())?.MerchantId
        ?? throw new InvalidOperationException("The caller has no merchant.");
}
