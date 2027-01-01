using DotNet.Testcontainers.Configurations;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PayCore.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace PayCore.Api.Tests;

/// <summary>
/// A throwaway PostgreSQL in Docker, thrown away after the run. These tests
/// never connect to any database you configured. A template database is
/// migrated once, and each test gets a fresh copy of it.
/// </summary>
public class PostgresFixture : IAsyncLifetime
{
    private const string Template = "paycore_template";
    private const string AppPassword = "test-only-password";

    private PostgreSqlContainer _container = null!;

    public async Task InitializeAsync()
    {
        // The clean-up helper is a second image; this fixture removes the container itself.
        TestcontainersSettings.ResourceReaperEnabled = false;
        _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
        await _container.StartAsync();

        // Stand-ins for Supabase's browser roles, to check they are given nothing.
        Execute("postgres", "CREATE ROLE anon NOLOGIN; CREATE ROLE authenticated NOLOGIN;");
        Execute("postgres", $"CREATE DATABASE {Template}");

        var options = new DbContextOptionsBuilder<PayCoreDbContext>();
        PostgresOptions.Apply(options, OwnerConnection(Template));
        await using (var db = new PayCoreDbContext(options.Options))
        {
            await db.Database.MigrateAsync();
        }

        Execute(Template, Script("app-role.sql").Replace("CHANGE_ME", AppPassword));
        Execute(Template, Script("app-grants.sql"));
        NpgsqlConnection.ClearAllPools();
    }

    public async Task DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        await _container.DisposeAsync();
    }

    /// <summary>One of the SQL files from docs/database.</summary>
    public static string Script(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

    /// <summary>A new, empty, migrated database.</summary>
    public string CreateDatabase()
    {
        var name = "test_" + Guid.NewGuid().ToString("N");
        Execute("postgres", $"CREATE DATABASE {name} TEMPLATE {Template}");
        return name;
    }

    /// <summary>As the database owner, for setting up and for checking.</summary>
    public string OwnerConnection(string database) =>
        // No pooling: every test has its own database, and idle pools would use up the server's connections.
        new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = database,
            Pooling = false
        }.ConnectionString;

    /// <summary>As the restricted role the API uses.</summary>
    public string AppConnection(string database) =>
        new NpgsqlConnectionStringBuilder(OwnerConnection(database))
        {
            Username = "paycore_app",
            Password = AppPassword
        }.ConnectionString;

    public void Execute(string database, string sql)
    {
        using var connection = new NpgsqlConnection(OwnerConnection(database));
        connection.Open();
        using var command = new NpgsqlCommand(sql, connection);
        command.ExecuteNonQuery();
    }
}

[CollectionDefinition(Name)]
public class DatabaseCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "database";
}
