using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PayCore.Infrastructure.Persistence;

/// <summary>
/// Used only by the <c>dotnet ef</c> tool. Migrations are run with their own,
/// more powerful, connection than the running API uses.
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<PayCoreDbContext>
{
    public const string ConnectionVariable = "PAYCORE_MIGRATIONS_CONNECTION";

    public PayCoreDbContext CreateDbContext(string[] args)
    {
        // Creating a migration does not connect; applying one needs the variable.
        var connection = Environment.GetEnvironmentVariable(ConnectionVariable)
            ?? "Host=localhost;Database=paycore_design_only";

        var options = new DbContextOptionsBuilder<PayCoreDbContext>();
        PostgresOptions.Apply(options, connection);
        return new PayCoreDbContext(options.Options);
    }
}
