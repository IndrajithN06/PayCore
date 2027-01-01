using System.Net;
using Npgsql;
using PayCore.Domain.Merchants;
using static PayCore.Api.Tests.Idempotency;

namespace PayCore.Api.Tests;

/// <summary>Creating a payment with an idempotency key.</summary>
[Collection(DatabaseCollection.Name)]
public class IdempotencyTests(PostgresFixture db)
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("has a space")]
    [InlineData("129")]
    public async Task A_missing_or_malformed_key_is_rejected_and_nothing_is_stored(string? key)
    {
        using var api = new ApiFactory(db);

        var response = await api.CreateClient().Create(key == "129" ? new string('k', 129) : key);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([Header], (await response.Json()).GetProperty("errors").Names());
        Assert.Empty(api.All());
    }

    [Fact]
    public async Task The_longest_allowed_key_is_accepted_and_recorded()
    {
        using var api = new ApiFactory(db);

        var response = await api.CreateClient().Create(new string('k', 128));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single(api.Keys());
    }

    [Fact]
    public async Task An_identical_retry_gets_the_original_response_and_creates_nothing()
    {
        using var api = new ApiFactory(db);
        var client = api.CreateClient();
        var key = NewKey();

        var first = await client.Create(key);
        var second = await client.Create(key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.Equal(first.Headers.Location, second.Headers.Location);
        Assert.False(first.Headers.Contains(ReplayedHeader));
        Assert.Equal(["true"], second.Headers.GetValues(ReplayedHeader));
        Assert.Single(api.All());
    }

    [Fact]
    public async Task The_stored_body_is_exactly_what_was_sent()
    {
        using var api = new ApiFactory(db);

        var response = await api.CreateClient().Create(NewKey());

        Assert.Equal(
            [await response.Content.ReadAsStringAsync()],
            api.Rows("SELECT response_body FROM paycore.idempotency_keys"));
    }

    [Fact]
    public async Task Field_order_and_spacing_do_not_make_a_different_request()
    {
        using var api = new ApiFactory(db);
        var client = api.CreateClient();
        var key = NewKey();

        await client.Create(key);
        var retry = await client.CreateRaw(
            key, $$"""{"currency":"INR",   "amount":200000,"orderId":"{{OrderId.ToUpperInvariant()}}"}""");

        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.Single(api.All());
    }

    [Theory]
    [InlineData(300000, OrderId)]
    [InlineData(200000, "9a0d6d1e-3a55-4f4e-9d55-6a1f7a3b2c10")]
    public async Task The_same_key_with_a_different_request_is_refused(long amount, string orderId)
    {
        using var api = new ApiFactory(db);
        var client = api.CreateClient();
        var key = NewKey();
        await client.Create(key);

        var response = await client.Create(key, amount, orderId);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("idempotency-key-reused", (await response.Json()).GetProperty("type").GetString());
        Assert.Equal(200000, Assert.Single(api.All()).Amount);
    }

    [Fact]
    public async Task An_invalid_request_does_not_use_up_the_key()
    {
        using var api = new ApiFactory(db);
        var client = api.CreateClient();
        var key = NewKey();

        var invalid = await client.Create(key, amount: 0);
        var corrected = await client.Create(key);

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.Created, corrected.StatusCode);
    }

    [Fact]
    public async Task Two_merchants_can_use_the_same_key()
    {
        using var api = new ApiFactory(db);
        var other = Guid.NewGuid();
        api.AddMerchant("Other Shop", other);
        var key = NewKey();

        var first = await api.CreateClient().Create(key);
        var second = await api.ClientFor(other).Create(key, amount: 5000);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(2, api.All().Count);
    }

    [Fact]
    public async Task A_second_API_instance_replays_what_the_first_committed()
    {
        using var api = new ApiFactory(db);
        var key = NewKey();
        // The client never reads this reply, as if the server died before sending it.
        await api.CreateClient().Create(key);

        using var restarted = new ApiFactory(db, database: api.Database) { OwnerId = api.OwnerId };
        var retry = await restarted.CreateClient().Create(key);

        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.Equal(["true"], retry.Headers.GetValues(ReplayedHeader));
        Assert.Single(api.All());
    }

    [Fact]
    public async Task A_replay_shows_the_original_result_while_a_read_shows_the_current_state()
    {
        using var api = new ApiFactory(db);
        var client = api.CreateClient();
        var key = NewKey();
        var created = await client.Create(key);
        var id = (await created.Json()).GetProperty("id").GetGuid();
        api.Update(id, payment => payment.Authorize());

        var replay = await client.Create(key);
        var current = await client.GetJson($"/api/payments/{id}");

        var replayed = await replay.Json();
        // The same payment as before, not a new one that also happens to be Created.
        Assert.Equal(id, replayed.GetProperty("id").GetGuid());
        Assert.Equal("Created", replayed.GetProperty("status").GetString());
        Assert.Equal("Authorized", current.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("payments")]
    [InlineData("idempotency_keys")]
    public async Task If_either_the_payment_or_the_key_cannot_be_saved_neither_is(string table)
    {
        using var api = new ApiFactory(db);
        var client = api.CreateClient();
        var key = NewKey();
        db.Execute(api.Database, $"""
            CREATE FUNCTION public.test_fail() RETURNS trigger LANGUAGE plpgsql AS
              $$ BEGIN RAISE EXCEPTION 'injected failure'; END $$;
            CREATE TRIGGER test_fail BEFORE INSERT ON paycore.{table}
              FOR EACH ROW EXECUTE FUNCTION public.test_fail();
            """);

        var failed = await client.Create(key);

        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.Empty(api.Keys());
        Assert.Empty(api.All());

        db.Execute(api.Database, $"DROP TRIGGER test_fail ON paycore.{table}");
        var retry = await client.Create(key);

        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.Single(api.All());
    }

    [Fact]
    public async Task Twenty_identical_requests_at_once_create_one_payment()
    {
        using var api = new ApiFactory(db);
        api.Settings["RateLimits:Writes"] = "1000";
        var client = api.CreateClient();
        var key = NewKey();

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => client.Create(key)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var bodies = await Task.WhenAll(responses.Select(r => r.Content.ReadAsStringAsync()));
        Assert.Single(bodies.Distinct());
        Assert.Single(api.All());
    }

    [Fact]
    public async Task A_viewer_cannot_replay_a_create()
    {
        using var api = new ApiFactory(db);
        var viewer = Guid.NewGuid();
        api.AddMember(api.MerchantId, viewer, MerchantRole.Viewer);
        var key = NewKey();
        await api.CreateClient().Create(key);

        var replay = await api.ClientFor(viewer).Create(key);

        Assert.Equal(HttpStatusCode.Forbidden, replay.StatusCode);
    }

    [Theory]
    [InlineData("UPDATE paycore.idempotency_keys SET response_status = 200")]
    [InlineData("DELETE FROM paycore.idempotency_keys")]
    public async Task The_API_role_cannot_change_or_remove_a_stored_answer(string sql)
    {
        using var api = new ApiFactory(db);
        await api.CreateClient().Create(NewKey());
        await using var connection = new NpgsqlConnection(db.AppConnection(api.Database));
        await connection.OpenAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(
            () => new NpgsqlCommand(sql, connection).ExecuteNonQueryAsync());

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }

    /// <summary>
    /// The first request is paused after writing its key and before committing, so
    /// the others are certain to reach the clash on the primary key.
    /// </summary>
    [Fact]
    public async Task Requests_that_arrive_before_the_first_commits_still_create_one_payment()
    {
        using var api = new ApiFactory(db);
        api.Settings["RateLimits:Writes"] = "1000";
        var client = api.CreateClient();
        var key = NewKey();
        await using var gate = await Gate.CloseAsync(api);

        var first = client.Create(key);
        await gate.WaitForBlockedAsync(1);
        var same = Enumerable.Range(0, 5).Select(_ => client.Create(key)).ToList();
        var different = client.Create(key, amount: 999);
        await gate.WaitForBlockedAsync(7);
        await gate.OpenAsync();

        var responses = await Task.WhenAll(same.Append(first));
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        Assert.Single((await Task.WhenAll(responses.Select(r => r.Content.ReadAsStringAsync()))).Distinct());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await different).StatusCode);
        Assert.Equal(200000, Assert.Single(api.All()).Amount);
    }
}
