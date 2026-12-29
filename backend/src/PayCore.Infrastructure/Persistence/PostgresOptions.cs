using Microsoft.EntityFrameworkCore;

namespace PayCore.Infrastructure.Persistence;

public static class PostgresOptions
{
    /// <summary>One place for the database settings, shared by the API, tools and tests.</summary>
    public static void Apply(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString, npgsql => npgsql
            .MigrationsHistoryTable("__ef_migrations", PayCoreDbContext.Schema)
            // One query per load, so a payment and its attempts come from the same moment.
            .UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery));
}
