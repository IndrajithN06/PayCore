using Microsoft.EntityFrameworkCore;
using Npgsql;
using PayCore.Domain.Merchants;
using PayCore.Domain.Payments;
using PayCore.Infrastructure.Merchants;
using PayCore.Infrastructure.Payments;
using PayCore.Infrastructure.Persistence;

namespace PayCore.Api.Tests;

[Collection(DatabaseCollection.Name)]
public class PersistenceTests(PostgresFixture db)
{
    private static readonly CancellationToken None = CancellationToken.None;

    private static DateTimeOffset At(int minute) => ApiFactory.Noon.AddMinutes(minute);

    /// <summary>A payment with every kind of history the domain can hold.</summary>
    private static Payment WithFullHistory()
    {
        var payment = Payment.Create(Guid.NewGuid(), 2_000_00, "INR", At(0));
        payment.Authorize();
        var first = payment.StartCapture(1_200_00, At(1));
        payment.RejectCapture(first, At(2));
        var second = payment.StartCapture(1_200_00, At(3));
        payment.ConfirmCapture(first, 1_200_00, At(4));
        payment.ConfirmCapture(second, 1_200_00, At(5));
        payment.ConfirmCapture(second, 1_300_00, At(6));
        payment.ConfirmCapture(Guid.NewGuid(), 50_00, At(7));
        foreach (var attempt in payment.CaptureAttempts.Where(a => a.Reference != first))
        {
            payment.RecordCaptureReversal(attempt.Reference, "rev-" + attempt.CapturedAmount, At(8));
        }
        payment.ReconcileCapture(first, new ProviderLookup("lookup-1", 1_200_00, At(9)), At(10));
        var release = payment.ReleaseReference!.Value;
        payment.RecordReleaseTimeout(release, At(11));
        payment.MarkReleaseFailed(release, "Provider refused.", At(12));
        payment.StartNewReleaseAttempt(At(13));
        return payment;
    }

    private async Task<Payment> Reload(ApiFactory api, Guid id)
    {
        await using var context = api.Db();
        return (await new PostgresPaymentStore(context).FindAsync(api.MerchantId, id, None))!;
    }

    private static void AssertSame(Payment expected, Payment actual) =>
        Assert.Equivalent(expected, actual, strict: true);

    [Fact]
    public async Task A_reload_restores_the_whole_aggregate_in_order()
    {
        using var api = new ApiFactory(db);
        var original = WithFullHistory();
        api.Save(original);

        var loaded = await Reload(api, original.Id);

        AssertSame(original, loaded);
        Assert.Equal(original.CaptureAttempts.Select(a => a.Reference), loaded.CaptureAttempts.Select(a => a.Reference));
        Assert.Equal(original.ReleaseAttempts.Select(a => a.Reference), loaded.ReleaseAttempts.Select(a => a.Reference));
        Assert.Equal(original.ReleaseReference, loaded.ReleaseReference);
        Assert.Equal(original.CaptureReference, loaded.CaptureReference);
        Assert.Equal(3, loaded.CaptureAttempts.Count);
        Assert.Single(loaded.CaptureLookups);
    }

    [Fact]
    public async Task Domain_methods_work_on_a_reloaded_payment_and_new_history_is_saved()
    {
        using var api = new ApiFactory(db);
        var payment = Payment.Create(Guid.NewGuid(), 2_000_00, "INR", At(0));
        payment.Authorize();
        payment.StartCapture(1_200_00, At(1));
        api.Save(payment);

        api.Update(payment.Id, p => p.ConfirmCapture(p.CaptureReference!.Value, 1_200_00, At(2)));
        api.Update(payment.Id, p => p.MarkReleaseFailed(p.ReleaseReference!.Value, "no", At(3)));
        api.Update(payment.Id, p => p.StartNewReleaseAttempt(At(4)));
        var loaded = await Reload(api, payment.Id);

        Assert.Equal(PaymentStatus.Captured, loaded.Status);
        Assert.Equal(1_200_00, loaded.AmountCaptured);
        Assert.Equal(800_00, loaded.OutstandingAuthorization);
        Assert.Equal(2, loaded.ReleaseAttempts.Count);
        Assert.Equal(ReleaseStatus.Pending, loaded.ReleaseStatus);
    }

    [Fact]
    public async Task Payments_survive_an_API_restart()
    {
        var database = db.CreateDatabase();
        var owner = Guid.NewGuid();
        Guid id;
        using (var first = new ApiFactory(db, database: database) { OwnerId = owner })
        {
            first.AddMerchant("Shop", owner);
            var response = await first.CreateClient().PostAsync("/api/payments", new StringContent(
                $$"""{ "orderId": "{{Guid.NewGuid()}}", "amount": 200000, "currency": "INR" }""",
                System.Text.Encoding.UTF8, "application/json"));
            id = Guid.Parse(response.Headers.Location!.OriginalString.Split('/')[^1]);
        }

        using var second = new ApiFactory(db, database: database) { OwnerId = owner };
        var detail = await second.CreateClient().GetJson($"/api/payments/{id}");

        Assert.Equal(200000, detail.GetProperty("amount").GetInt64());
    }

    [Fact]
    public async Task The_second_of_two_concurrent_saves_is_refused_even_for_a_history_only_change()
    {
        using var api = new ApiFactory(db);
        var payment = WithFullHistory();
        api.Save(payment);
        await using var one = api.Db();
        await using var two = api.Db();
        var first = (await new PostgresPaymentStore(one).FindAsync(api.MerchantId, payment.Id, None))!;
        var second = (await new PostgresPaymentStore(two).FindAsync(api.MerchantId, payment.Id, None))!;

        first.RecordReleaseTimeout(first.ReleaseReference!.Value, At(20));
        await one.SaveChangesAsync();
        second.RecordReleaseTimeout(second.ReleaseReference!.Value, At(21));

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => two.SaveChangesAsync());
    }

    [Fact]
    public async Task A_failed_save_writes_nothing()
    {
        using var api = new ApiFactory(db);
        await using var context = api.Db();
        var merchant = Merchant.Create("Half", At(0));
        // The same user is already a member, so the second insert must fail.
        var duplicate = MerchantUser.Create(merchant.Id, api.OwnerId, MerchantRole.Owner, At(0));

        var created = await new PostgresMerchantStore(context).TryCreateAsync(merchant, duplicate, None);

        Assert.False(created);
        await using var check = api.Db();
        Assert.Equal(1, await check.Merchants.CountAsync());
    }

    [Theory]
    [InlineData("amount = 0")]
    [InlineData("amount_captured = amount + 1")]
    [InlineData("amount_refunded = 1")]
    [InlineData("merchant_id = '019f0000-0000-7000-8000-000000000009'")]
    public void The_database_itself_refuses_impossible_rows(string assignment)
    {
        using var api = new ApiFactory(db);
        api.Add();

        Assert.Throws<PostgresException>(() => db.Execute(api.Database, $"UPDATE paycore.payments SET {assignment}"));
    }

    [Fact]
    public async Task The_model_has_no_changes_missing_a_migration()
    {
        using var api = new ApiFactory(db);
        await using var context = api.Db();

        Assert.False(context.Database.HasPendingModelChanges());
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
    }

    [Theory]
    [InlineData("DELETE FROM paycore.payments")]
    [InlineData("CREATE TABLE paycore.other (id int)")]
    [InlineData("SELECT * FROM paycore.__ef_migrations")]
    [InlineData("ALTER TABLE paycore.payments DISABLE ROW LEVEL SECURITY")]
    public async Task The_API_role_cannot_do_more_than_it_needs(string sql)
    {
        using var api = new ApiFactory(db);
        await using var connection = new NpgsqlConnection(db.AppConnection(api.Database));
        await connection.OpenAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(
            () => new NpgsqlCommand(sql, connection).ExecuteNonQueryAsync());

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }

    [Theory]
    [InlineData("anon")]
    [InlineData("authenticated")]
    public async Task Supabase_browser_roles_cannot_reach_the_tables(string role)
    {
        using var api = new ApiFactory(db);
        api.Add();
        await using var connection = new NpgsqlConnection(db.OwnerConnection(api.Database));
        await connection.OpenAsync();
        await new NpgsqlCommand($"SET ROLE {role}", connection).ExecuteNonQueryAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(
            () => new NpgsqlCommand("SELECT * FROM paycore.payments", connection).ExecuteNonQueryAsync());

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }

    [Fact]
    public async Task Row_level_security_hides_rows_even_if_a_grant_is_added_by_mistake()
    {
        using var api = new ApiFactory(db);
        api.Add();
        db.Execute(api.Database, "GRANT USAGE ON SCHEMA paycore TO anon; GRANT SELECT ON paycore.payments TO anon;");
        await using var connection = new NpgsqlConnection(db.OwnerConnection(api.Database));
        await connection.OpenAsync();
        await new NpgsqlCommand("SET ROLE anon", connection).ExecuteNonQueryAsync();

        var rows = await new NpgsqlCommand("SELECT count(*) FROM paycore.payments", connection).ExecuteScalarAsync();

        Assert.Equal(0L, rows);
    }
}
