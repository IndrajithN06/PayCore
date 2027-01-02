using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace PayCore.Api.Tests;

[Collection(DatabaseCollection.Name)]
public class RouteGuardTests(PostgresFixture db)
{
    /// <summary>
    /// Fails when an endpoint is added, so that a new money command is a deliberate
    /// change. The bank behind them is a simulation.
    /// </summary>
    [Fact]
    public void Only_the_approved_routes_exist()
    {
        // Development registers the most routes.
        using var api = new ApiFactory(db, "Development");

        var routes = api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Cast<RouteEndpoint>()
            .Select(e =>
            {
                var methods = e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["ANY"];
                return $"{string.Join(",", methods)} {e.RoutePattern.RawText!.TrimEnd('/')}";
            })
            .Order(StringComparer.Ordinal);

        Assert.Equal(
            [
                "GET /api/dashboard/summary",
                "GET /api/me",
                "GET /api/payments",
                "GET /api/payments/{id:guid}",
                "GET /api/payments/{id:guid}/ledger",
                "GET /health",
                "GET /health/ready",
                "GET /openapi/{documentName}.json",
                "POST /api/onboarding/merchant",
                "POST /api/payments",
                "POST /api/payments/{id:guid}/authorize",
                "POST /api/payments/{id:guid}/capture",
                "POST /api/payments/{id:guid}/void"
            ],
            routes);
    }
}
