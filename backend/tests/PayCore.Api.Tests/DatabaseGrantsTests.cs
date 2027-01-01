using Npgsql;

namespace PayCore.Api.Tests;

/// <summary>Checks app-grants.sql, which a person runs after every migration.</summary>
[Collection(DatabaseCollection.Name)]
public class DatabaseGrantsTests(PostgresFixture db)
{
    // Every table the migrations made, except EF's own history, which the API never reads.
    private const string Tables = """
        FROM pg_class c
        JOIN pg_namespace n ON n.oid = c.relnamespace
        WHERE n.nspname = 'paycore' AND c.relkind = 'r' AND c.relname <> '__ef_migrations'
        """;

    [Fact]
    public async Task Every_table_can_be_used_by_the_API_and_is_protected()
    {
        using var api = new ApiFactory(db);

        // A new table that was left out of app-grants.sql, or has no row level security, is listed.
        var wrong = await Query(api.Database, $"""
            SELECT c.relname {Tables}
              AND NOT (c.relrowsecurity
                AND has_table_privilege('paycore_app', c.oid, 'SELECT')
                AND has_table_privilege('paycore_app', c.oid, 'INSERT')
                AND EXISTS (SELECT 1 FROM pg_policy p WHERE p.polrelid = c.oid))
            """);

        Assert.Empty(wrong);
    }

    [Fact]
    public async Task The_API_can_never_delete_or_truncate()
    {
        using var api = new ApiFactory(db);

        var wrong = await Query(api.Database, $"""
            SELECT c.relname {Tables}
              AND has_table_privilege('paycore_app', c.oid, 'DELETE, TRUNCATE')
            """);

        Assert.Empty(wrong);
    }

    [Fact]
    public async Task Running_it_again_on_a_used_database_gives_the_same_permissions()
    {
        using var api = new ApiFactory(db);
        var payment = api.Add();
        var expected = await Permissions(api.Database);
        // An existing database that has drifted: one right too many, one too few, no policy.
        db.Execute(api.Database, """
            GRANT DELETE ON paycore.payments TO paycore_app;
            REVOKE UPDATE ON paycore.payments FROM paycore_app;
            DROP POLICY paycore_app_access ON paycore.payments;
            """);

        db.Execute(api.Database, PostgresFixture.Script("app-grants.sql"));
        db.Execute(api.Database, PostgresFixture.Script("app-grants.sql"));

        Assert.Equal(expected, await Permissions(api.Database));
        // The API's role still reads the row that was there before.
        Assert.Equal(
            [payment.Id.ToString()],
            await Query(api.Database, "SELECT id::text FROM paycore.payments", db.AppConnection(api.Database)));
    }

    private Task<List<string>> Permissions(string database) => Query(database, $"""
        SELECT c.relname || ':' || p.privilege
            || ':' || has_table_privilege('paycore_app', c.oid, p.privilege)
            || ':' || (SELECT count(*) FROM pg_policy x WHERE x.polrelid = c.oid)
        FROM pg_class c
        JOIN pg_namespace n ON n.oid = c.relnamespace
        CROSS JOIN unnest(ARRAY['SELECT', 'INSERT', 'UPDATE', 'DELETE', 'TRUNCATE']) AS p(privilege)
        WHERE n.nspname = 'paycore' AND c.relkind = 'r'
        ORDER BY 1
        """);

    private async Task<List<string>> Query(string database, string sql, string? connectionString = null)
    {
        await using var connection = new NpgsqlConnection(connectionString ?? db.OwnerConnection(database));
        await connection.OpenAsync();
        await using var reader = await new NpgsqlCommand(sql, connection).ExecuteReaderAsync();

        var rows = new List<string>();
        while (await reader.ReadAsync())
        {
            rows.Add(reader.GetString(0));
        }

        return rows;
    }
}
