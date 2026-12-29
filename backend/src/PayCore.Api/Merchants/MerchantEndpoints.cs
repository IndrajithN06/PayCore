using PayCore.Api.Auth;
using PayCore.Domain.Merchants;
using PayCore.Infrastructure.Merchants;

namespace PayCore.Api.Merchants;

public record OnboardingRequest(string? Name);

public record MerchantResponse(Guid Id, string Name);

/// <summary>Both are null until the user has completed onboarding.</summary>
public record MeResponse(MerchantResponse? Merchant, MerchantRole? Role);

public static class MerchantEndpoints
{
    // These two need a signed-in user, from the fallback policy, but no merchant yet.
    public static void MapMerchantEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/me", async (CurrentMerchant current) =>
            {
                var membership = await current.FindAsync();

                return Results.Ok(membership is null
                    ? new MeResponse(null, null)
                    : new MeResponse(new MerchantResponse(membership.MerchantId, membership.MerchantName), membership.Role));
            })
            .WithTags("Merchants")
            .Produces<MeResponse>();

        app.MapPost("/api/onboarding/merchant", async (
                OnboardingRequest request,
                CurrentMerchant current,
                IMerchantStore merchants,
                TimeProvider time,
                CancellationToken cancellationToken) =>
            {
                var name = request.Name?.Trim() ?? "";
                if (name.Length is 0 or > Merchant.MaxNameLength)
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["name"] = [$"Business name must be 1 to {Merchant.MaxNameLength} characters."]
                    });
                }

                var now = time.GetUtcNow();
                var merchant = Merchant.Create(name, now);
                var owner = MerchantUser.Create(merchant.Id, current.UserId, MerchantRole.Owner, now);

                return await merchants.TryCreateAsync(merchant, owner, cancellationToken)
                    ? Results.Created("/api/me", new MeResponse(new MerchantResponse(merchant.Id, merchant.Name), owner.Role))
                    : Results.Problem(
                        statusCode: StatusCodes.Status409Conflict, title: "You already belong to a merchant.");
            })
            .WithTags("Merchants")
            .Produces<MeResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
