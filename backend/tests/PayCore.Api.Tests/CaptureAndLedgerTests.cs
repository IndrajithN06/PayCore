using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using PayCore.Domain.Merchants;
using PayCore.Domain.Payments;
using static PayCore.Api.Tests.Idempotency;

namespace PayCore.Api.Tests;

[Collection(DatabaseCollection.Name)]
public class CaptureAndLedgerTests(PostgresFixture db)
{
    private static Task<HttpResponseMessage> Capture(HttpClient client, Guid id, long? amount) =>
        client.PostAsJsonAsync($"/api/payments/{id}/capture", new { amount });

    private static Payment Authorized(ApiFactory api) => api.Add(arrange: p => p.Authorize());

    private static List<string> Lines(ApiFactory api) => api.Rows(
        "SELECT account || ' ' || direction || ' ' || amount FROM paycore.ledger_entries ORDER BY direction DESC");

    private static void AssertNothingPosted(ApiFactory api)
    {
        Assert.Empty(api.Rows("SELECT id FROM paycore.ledger_transactions"));
        Assert.Empty(Lines(api));
    }

    [Theory]
    [InlineData(200000, 0, "None")]
    [InlineData(120000, 80000, "Released")]
    public async Task A_capture_posts_balanced_lines_and_releases_the_rest(
        long amount, long released, string releaseStatus)
    {
        using var api = new ApiFactory(db);
        var payment = Authorized(api);
        var client = api.CreateClient();

        var response = await Capture(client, payment.Id, amount);
        var saved = await client.GetJson($"/api/payments/{payment.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Captured", saved.GetProperty("status").GetString());
        Assert.Equal(amount, saved.GetProperty("amountCaptured").GetInt64());
        Assert.Equal(released, saved.GetProperty("amountReleased").GetInt64());
        Assert.Equal(releaseStatus, saved.GetProperty("releaseStatus").GetString());
        Assert.Equal(0, saved.GetProperty("outstandingAuthorization").GetInt64());
        Assert.Equal([$"ProviderClearing Debit {amount}", $"MerchantPayable Credit {amount}"], Lines(api));

        var posting = Assert.Single((await client.GetJson($"/api/payments/{payment.Id}/ledger")).EnumerateArray());
        Assert.Equal("Capture", posting.GetProperty("kind").GetString());
        Assert.Equal(amount, posting.GetProperty("amount").GetInt64());
        Assert.Equal(2, posting.GetProperty("entries").GetArrayLength());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(200001L)]
    public async Task An_amount_outside_the_hold_is_rejected_and_nothing_changes(long? amount)
    {
        using var api = new ApiFactory(db);
        var payment = Authorized(api);

        var response = await Capture(api.CreateClient(), payment.Id, amount);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["amount"], (await response.Json()).GetProperty("errors").Names());
        Assert.Equal(PaymentStatus.Authorized, Assert.Single(api.All()).Status);
        AssertNothingPosted(api);
    }

    [Fact]
    public async Task Capture_is_refused_before_authorization_after_a_capture_and_after_void()
    {
        using var api = new ApiFactory(db);
        var client = api.CreateClient();
        var created = api.Add();
        var captured = Authorized(api);
        var voided = Authorized(api);
        await client.PostAsync($"/api/payments/{voided.Id}/void", null);
        await Capture(client, captured.Id, 1000);

        Assert.Equal(HttpStatusCode.Conflict, (await Capture(client, created.Id, 1000)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Capture(client, captured.Id, 1000)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Capture(client, voided.Id, 1000)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Conflict, (await client.PostAsync($"/api/payments/{captured.Id}/void", null)).StatusCode);
        Assert.Single(api.Rows("SELECT id FROM paycore.ledger_transactions"));
    }

    /// <summary>Both read the payment before either saves.</summary>
    [Fact]
    public async Task Two_captures_saving_at_once_post_only_once()
    {
        using var api = new ApiFactory(db);
        var payment = Authorized(api);
        var client = api.CreateClient();
        await using var gate = await Gate.CloseAsync(api, "AFTER UPDATE ON paycore.payments");

        var first = Capture(client, payment.Id, 150000);
        await gate.WaitForBlockedAsync(1);
        var second = Capture(client, payment.Id, 150000);
        await gate.WaitForBlockedAsync(2);
        await gate.OpenAsync();

        var statuses = new[] { (await first).StatusCode, (await second).StatusCode };
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], statuses.Order());
        Assert.Single(api.Rows("SELECT id FROM paycore.ledger_transactions"));
        Assert.Equal(2, Lines(api).Count);
    }

    [Fact]
    public async Task A_void_racing_a_capture_cannot_both_succeed()
    {
        using var api = new ApiFactory(db);
        var payment = Authorized(api);
        var client = api.CreateClient();
        await using var gate = await Gate.CloseAsync(api, "AFTER UPDATE ON paycore.payments");

        var capture = Capture(client, payment.Id, 150000);
        await gate.WaitForBlockedAsync(1);
        var cancel = client.PostAsync($"/api/payments/{payment.Id}/void", null);
        await gate.WaitForBlockedAsync(2);
        await gate.OpenAsync();

        Assert.Equal(HttpStatusCode.OK, (await capture).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await cancel).StatusCode);
        Assert.Equal(PaymentStatus.Captured, Assert.Single(api.All()).Status);
    }

    [Theory]
    [InlineData("ledger_transactions")]
    [InlineData("ledger_entries")]
    public async Task If_the_ledger_cannot_be_written_the_payment_does_not_change(string table)
    {
        using var api = new ApiFactory(db);
        var payment = Authorized(api);
        db.Execute(api.Database, $"""
            CREATE FUNCTION public.test_fail() RETURNS trigger LANGUAGE plpgsql AS
              $$ BEGIN RAISE EXCEPTION 'injected failure'; END $$;
            CREATE TRIGGER test_fail BEFORE INSERT ON paycore.{table}
              FOR EACH ROW EXECUTE FUNCTION public.test_fail();
            """);

        var response = await Capture(api.CreateClient(), payment.Id, 1000);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var saved = Assert.Single(api.All());
        Assert.Equal(PaymentStatus.Authorized, saved.Status);
        Assert.Empty(saved.CaptureAttempts);
        AssertNothingPosted(api);
    }

    [Fact]
    public async Task Another_merchant_can_neither_capture_nor_read_the_ledger()
    {
        using var api = new ApiFactory(db);
        var other = Guid.NewGuid();
        api.AddMerchant("Other Shop", other);
        var payment = Authorized(api);
        await Capture(api.CreateClient(), payment.Id, 1000);
        var uncaptured = Authorized(api);

        var capture = await Capture(api.ClientFor(other), uncaptured.Id, 1000);
        var ledger = await api.ClientFor(other).GetAsync($"/api/payments/{payment.Id}/ledger");

        Assert.Equal(HttpStatusCode.NotFound, capture.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, ledger.StatusCode);
    }

    [Fact]
    public async Task A_viewer_can_read_the_ledger_but_not_capture()
    {
        using var api = new ApiFactory(db);
        var viewer = Guid.NewGuid();
        api.AddMember(api.MerchantId, viewer, MerchantRole.Viewer);
        var payment = Authorized(api);

        var capture = await Capture(api.ClientFor(viewer), payment.Id, 1000);
        var ledger = await api.ClientFor(viewer).GetJson($"/api/payments/{payment.Id}/ledger");

        Assert.Equal(HttpStatusCode.Forbidden, capture.StatusCode);
        Assert.Equal(0, ledger.GetArrayLength());
    }

    // The rules below are the database's own, checked as the API's role, without the API.

    private async Task<string> Refused(ApiFactory api, string sql)
    {
        await using var connection = new NpgsqlConnection(db.AppConnection(api.Database));
        await connection.OpenAsync();
        var error = await Assert.ThrowsAsync<PostgresException>(
            () => new NpgsqlCommand(sql, connection).ExecuteNonQueryAsync());
        return error.SqlState;
    }

    private static string Posting(
        ApiFactory api, Payment payment, long amount, long debit, long credit, Guid? merchantId = null)
    {
        var id = Guid.NewGuid();
        var reference = payment.CaptureAttempts.Single().Reference;
        var header = $"""
            INSERT INTO paycore.ledger_transactions
              (id, merchant_id, payment_id, attempt_reference, kind, amount, currency, created_at)
            VALUES ('{id}', '{merchantId ?? api.MerchantId}', '{payment.Id}', '{reference}',
                    'Capture', {amount}, 'INR', now());
            """;
        var lines = new[] { ("Debit", debit), ("Credit", credit) }
            .Where(line => line.Item2 != 0)
            .Select(line => $"""
                INSERT INTO paycore.ledger_entries (transaction_id, account, direction, amount)
                VALUES ('{id}', 'ProviderClearing', '{line.Item1}', {line.Item2});
                """);

        // Several statements in one command run as one transaction.
        return header + string.Concat(lines);
    }

    /// <summary>A captured payment with no posting, which only a direct write can produce.</summary>
    private static Payment CapturedWithoutPosting(ApiFactory api) => api.Add(arrange: p =>
    {
        p.Authorize();
        var reference = p.StartCapture(1000, ApiFactory.Noon);
        p.ConfirmCapture(reference, 1000, ApiFactory.Noon);
    });

    [Theory]
    [InlineData(1000, 1000, 900)]
    [InlineData(1000, 900, 1000)]
    [InlineData(1000, 1000, 0)]
    [InlineData(1000, 0, 0)]
    [InlineData(1000, 900, 900)]
    [InlineData(900, 900, 900)]
    public async Task The_database_refuses_a_posting_that_does_not_balance_or_match(
        long amount, long debit, long credit)
    {
        using var api = new ApiFactory(db);
        var payment = CapturedWithoutPosting(api);

        var state = await Refused(api, Posting(api, payment, amount, debit, credit));

        Assert.Equal(PostgresErrorCodes.CheckViolation, state);
        AssertNothingPosted(api);
    }

    [Fact]
    public async Task The_database_refuses_a_posting_under_another_merchant()
    {
        using var api = new ApiFactory(db);
        var otherMerchant = api.AddMerchant("Other Shop", Guid.NewGuid());
        var payment = CapturedWithoutPosting(api);

        var state = await Refused(api, Posting(api, payment, 1000, 1000, 1000, otherMerchant));

        Assert.Equal(PostgresErrorCodes.CheckViolation, state);
    }

    [Fact]
    public async Task The_database_allows_one_capture_posting_and_no_later_changes()
    {
        using var api = new ApiFactory(db);
        var payment = Authorized(api);
        await Capture(api.CreateClient(), payment.Id, 1000);
        var saved = Assert.Single(api.All());
        var posting = Assert.Single(api.Rows("SELECT id FROM paycore.ledger_transactions"));

        Assert.Equal(
            PostgresErrorCodes.UniqueViolation,
            await Refused(api, Posting(api, saved, 1000, 1000, 1000)));
        // Even a pair that balances with itself.
        Assert.Equal(PostgresErrorCodes.CheckViolation, await Refused(api, $"""
            INSERT INTO paycore.ledger_entries (transaction_id, account, direction, amount)
            VALUES ('{posting}', 'ProviderClearing', 'Debit', 5), ('{posting}', 'MerchantPayable', 'Credit', 5)
            """));
        foreach (var sql in new[]
        {
            "UPDATE paycore.ledger_entries SET amount = 1",
            "DELETE FROM paycore.ledger_entries",
            "UPDATE paycore.ledger_transactions SET amount = 1",
            "DELETE FROM paycore.ledger_transactions"
        })
        {
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, await Refused(api, sql));
        }
        Assert.Equal(2, Lines(api).Count);
    }
}
