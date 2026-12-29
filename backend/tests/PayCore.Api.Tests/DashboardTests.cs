using System.Text.Json;
using PayCore.Domain.Payments;

namespace PayCore.Api.Tests;

[Collection(DatabaseCollection.Name)]
public class DashboardTests(PostgresFixture db)
{
    private static Action<Payment> Capture(long amount) => payment =>
    {
        payment.Authorize();
        var reference = payment.StartCapture(amount, ApiFactory.Noon.AddMinutes(1));
        payment.ConfirmCapture(reference, amount, ApiFactory.Noon.AddMinutes(2));
    };

    private static (string Currency, long Gross)[] Totals(JsonElement summary) =>
        summary.GetProperty("totals").EnumerateArray()
            .Select(t => (t.GetProperty("currency").GetString()!, t.GetProperty("grossCaptured").GetInt64()))
            .ToArray();

    private static int Count(JsonElement summary, string status) =>
        summary.GetProperty("countsByStatus").GetProperty(status).GetInt32();

    [Fact]
    public async Task Empty_dashboard_has_zero_for_every_status_and_total()
    {
        using var api = new ApiFactory(db);

        var summary = await api.CreateClient().GetJson("/api/dashboard/summary");

        Assert.Equal(Enum.GetNames<PaymentStatus>().Order(), summary.GetProperty("countsByStatus").Names());
        Assert.All(Enum.GetNames<PaymentStatus>(), status => Assert.Equal(0, Count(summary, status)));
        Assert.Equal(0, summary.GetProperty("needingReconciliation").GetInt32());
        Assert.Equal([("INR", 0L)], Totals(summary));
    }

    [Fact]
    public async Task Counts_statuses_and_adds_gross_captured_ignoring_refunds()
    {
        using var api = new ApiFactory(db);
        api.Add();
        api.Add(arrange: p => p.Authorize());
        api.Add(arrange: Capture(1_200_00));
        api.Add(arrange: p =>
        {
            Capture(2_000_00)(p);
            p.Refund(500_00);
        });

        var summary = await api.CreateClient().GetJson("/api/dashboard/summary");

        Assert.Equal(1, Count(summary, "Created"));
        Assert.Equal(1, Count(summary, "Authorized"));
        Assert.Equal(1, Count(summary, "Captured"));
        Assert.Equal(1, Count(summary, "PartiallyRefunded"));
        Assert.Equal([("INR", 3_200_00L)], Totals(summary));
        Assert.Equal(["currency", "grossCaptured"], summary.GetProperty("totals")[0].Names());
    }

    [Fact]
    public async Task Currencies_are_never_combined()
    {
        using var api = new ApiFactory(db);
        api.Add(arrange: Capture(1_000));
        // The API only creates INR, so this one goes straight into the store.
        var dollars = Payment.Create(Guid.NewGuid(), 500, "USD", ApiFactory.Noon);
        Capture(500)(dollars);
        api.Save(dollars);

        var summary = await api.CreateClient().GetJson("/api/dashboard/summary");

        Assert.Equal([("INR", 1_000L), ("USD", 500L)], Totals(summary));
    }

    [Fact]
    public async Task Counts_payments_needing_reconciliation_and_leaves_out_disputed_money()
    {
        using var api = new ApiFactory(db);
        api.Add(arrange: p =>
        {
            p.Authorize();
            var reference = p.StartCapture(1_200_00, ApiFactory.Noon);
            p.RejectCapture(reference, ApiFactory.Noon);
            p.ConfirmCapture(reference, 1_200_00, ApiFactory.Noon);
        });
        api.Add(arrange: Capture(100));

        var summary = await api.CreateClient().GetJson("/api/dashboard/summary");

        Assert.Equal(1, summary.GetProperty("needingReconciliation").GetInt32());
        Assert.Equal([("INR", 100L)], Totals(summary));
    }
}
