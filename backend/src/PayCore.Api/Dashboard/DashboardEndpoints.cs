using PayCore.Api.Auth;
using PayCore.Api.Payments;

namespace PayCore.Api.Dashboard;

public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/dashboard/summary", async (PaymentService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.SummarizeAsync(cancellationToken)))
            .RequireAuthorization(MerchantPolicies.Read)
            .WithTags("Dashboard")
            .Produces<DashboardSummary>();
    }
}
