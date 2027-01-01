using Npgsql;

namespace PayCore.Api.Persistence;

/// <summary>
/// Stops a development run from using a shared or hosted database by accident,
/// for example a Supabase connection string left in user secrets.
/// </summary>
public static class LocalDatabaseGuard
{
    /// <summary>Set to true to use a remote database from Development on purpose.</summary>
    public const string OverrideSetting = "Database:AllowRemoteInDevelopment";

    private static readonly string[] LocalHosts = ["localhost", "127.0.0.1", "::1"];

    public static void Check(string connectionString, bool isDevelopment, bool allowRemote)
    {
        if (!isDevelopment || allowRemote)
        {
            return;
        }

        // Npgsql accepts several hosts separated by commas, each with an optional port.
        var hosts = new NpgsqlConnectionStringBuilder(connectionString).Host?.Split(',') ?? [];

        if (hosts.Length == 0 || !hosts.All(IsLocal))
        {
            // The message never includes the connection string, which holds a password.
            throw new InvalidOperationException(
                "ConnectionStrings:PayCore points to a database that is not on this machine. "
                + "Run scripts/local-db.ps1 to use the local one (see docs/setup-local.md), "
                + $"or set {OverrideSetting}=true if you really mean it.");
        }
    }

    private static bool IsLocal(string host)
    {
        var name = host.Trim();
        return LocalHosts.Any(local =>
            name.Equals(local, StringComparison.OrdinalIgnoreCase)
            || name.StartsWith(local + ":", StringComparison.OrdinalIgnoreCase));
    }
}
