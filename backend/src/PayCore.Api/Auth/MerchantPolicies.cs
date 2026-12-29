using Microsoft.AspNetCore.Authorization;
using PayCore.Domain.Merchants;

namespace PayCore.Api.Auth;

public static class MerchantPolicies
{
    /// <summary>Any member of a merchant.</summary>
    public const string Read = "merchant:read";

    /// <summary>An owner or admin.</summary>
    public const string Write = "merchant:write";

    public static void Configure(AuthorizationOptions options)
    {
        // Anything not explicitly public needs a signed-in user.
        options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();

        options.AddPolicy(Read, policy => policy
            .RequireAuthenticatedUser()
            .AddRequirements(new MerchantRoleRequirement(
                MerchantRole.Owner, MerchantRole.Admin, MerchantRole.Viewer)));
        options.AddPolicy(Write, policy => policy
            .RequireAuthenticatedUser()
            .AddRequirements(new MerchantRoleRequirement(MerchantRole.Owner, MerchantRole.Admin)));
    }
}

public class MerchantRoleRequirement(params MerchantRole[] roles) : IAuthorizationRequirement
{
    public IReadOnlyList<MerchantRole> Roles { get; } = roles;
}

public class MerchantRoleHandler(CurrentMerchant current) : AuthorizationHandler<MerchantRoleRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, MerchantRoleRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var membership = await current.FindAsync();
        if (membership is not null && requirement.Roles.Contains(membership.Role))
        {
            context.Succeed(requirement);
        }
    }
}
