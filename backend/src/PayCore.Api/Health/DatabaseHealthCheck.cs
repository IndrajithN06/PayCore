using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using PayCore.Infrastructure.Persistence;

namespace PayCore.Api.Health;

/// <summary>
/// Reads one table with the API's own role, so it fails when the database is
/// unreachable, paused, not migrated or missing a grant. Says nothing about why.
/// </summary>
public class DatabaseHealthCheck(PayCoreDbContext db, ILogger<DatabaseHealthCheck> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await db.Merchants.AsNoTracking().AnyAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception exception)
        {
            // The detail goes to the server log, never to the caller.
            logger.LogError(exception, "The database is not reachable.");
            return HealthCheckResult.Unhealthy();
        }
    }
}
