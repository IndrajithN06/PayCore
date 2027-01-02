using System.Text;
using System.Text.Json;
using Npgsql;

namespace PayCore.Api.Tests;

/// <summary>Requests and database checks shared by the idempotency tests.</summary>
internal static class Idempotency
{
    public const string Header = "Idempotency-Key";
    public const string ReplayedHeader = "Idempotency-Replayed";
    public const string OrderId = "3f1c9a52-7b0e-4c55-9a1d-2b6f0e8c4d11";

    public static string NewKey() => Guid.NewGuid().ToString();

    public static Task<HttpResponseMessage> Create(
        this HttpClient client, string? key, long amount = 200000, string orderId = OrderId) =>
        client.CreateRaw(key, $$"""{ "orderId": "{{orderId}}", "amount": {{amount}}, "currency": "INR" }""");

    public static Task<HttpResponseMessage> CreateRaw(this HttpClient client, string? key, string body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/payments")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        if (key is not null)
        {
            request.Headers.TryAddWithoutValidation(Header, key);
        }

        return client.SendAsync(request);
    }

    public static async Task<JsonElement> Json(this HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    /// <summary>The first column of every row, read as the database owner.</summary>
    public static List<string> Rows(this ApiFactory api, string sql)
    {
        using var connection = new NpgsqlConnection(api.Postgres.OwnerConnection(api.Database));
        connection.Open();
        using var reader = new NpgsqlCommand(sql, connection).ExecuteReader();

        var rows = new List<string>();
        while (reader.Read())
        {
            rows.Add(Convert.ToString(reader.GetValue(0))!);
        }

        return rows;
    }

    public static List<string> Keys(this ApiFactory api) =>
        api.Rows("SELECT key FROM paycore.idempotency_keys");
}

/// <summary>
/// Pauses whichever request writes first (a key, unless told otherwise), after the
/// write and before its commit. It exists only in the test's own database: a trigger waits for a lock
/// that the test holds. Every other request with that key then waits on the
/// primary key, so the order of events is chosen, not left to chance.
/// </summary>
internal sealed class Gate : IAsyncDisposable
{
    private const int Lock = 4242;

    private readonly NpgsqlConnection _connection;

    private Gate(NpgsqlConnection connection) => _connection = connection;

    public static async Task<Gate> CloseAsync(
        ApiFactory api, string when = "AFTER INSERT ON paycore.idempotency_keys")
    {
        api.Postgres.Execute(api.Database, $"""
            CREATE FUNCTION public.test_gate() RETURNS trigger LANGUAGE plpgsql AS
              $$ BEGIN PERFORM pg_advisory_xact_lock({Lock}); RETURN NEW; END $$;
            CREATE TRIGGER test_gate {when}
              FOR EACH ROW EXECUTE FUNCTION public.test_gate();
            """);

        var connection = new NpgsqlConnection(api.Postgres.OwnerConnection(api.Database));
        await connection.OpenAsync();
        await Run(connection, $"SELECT pg_advisory_lock({Lock})");
        return new Gate(connection);
    }

    public Task OpenAsync() => Run(_connection, $"SELECT pg_advisory_unlock({Lock})");

    /// <summary>Waits until this many requests are blocked inside the database.</summary>
    public async Task WaitForBlockedAsync(int expected)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        long blocked;
        do
        {
            await using var command = new NpgsqlCommand(
                "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'",
                _connection);
            blocked = (long)(await command.ExecuteScalarAsync())!;
            if (blocked == expected)
            {
                return;
            }

            await Task.Delay(20);
        }
        while (DateTime.UtcNow < deadline);

        Assert.Fail($"Expected {expected} blocked requests, saw {blocked}.");
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();

    private static async Task Run(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
