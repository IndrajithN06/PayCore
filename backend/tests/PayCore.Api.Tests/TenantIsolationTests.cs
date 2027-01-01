using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PayCore.Domain.Merchants;
using PayCore.Domain.Payments;

namespace PayCore.Api.Tests;

[Collection(DatabaseCollection.Name)]
public class TenantIsolationTests(PostgresFixture db)
{
    private static object NewPayment(Guid? merchantId = null) =>
        new { orderId = Guid.NewGuid(), amount = 100, currency = "INR", merchantId };

    private static void Capture(Payment payment)
    {
        payment.Authorize();
        var reference = payment.StartCapture(700_00, ApiFactory.Noon);
        payment.ConfirmCapture(reference, 700_00, ApiFactory.Noon);
    }

    [Fact]
    public async Task A_user_without_a_merchant_is_403_on_payment_data()
    {
        using var api = new ApiFactory(db);
        var payment = api.Add();
        var stranger = api.ClientFor(Guid.NewGuid());

        foreach (var url in new[] { "/api/payments", $"/api/payments/{payment.Id}", "/api/dashboard/summary" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await stranger.GetAsync(url)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.PostAsJsonAsync("/api/payments", NewPayment())).StatusCode);
        Assert.Single(api.All());
    }

    [Fact]
    public async Task One_merchant_cannot_see_anothers_payments_or_totals()
    {
        using var api = new ApiFactory(db);
        var ownerB = Guid.NewGuid();
        var merchantB = api.AddMerchant("Merchant B", ownerB);
        var mine = api.Add(arrange: Capture);
        var theirs = api.Add(arrange: p => p.Authorize(), merchantId: merchantB);
        var a = api.CreateClient();
        var b = api.ClientFor(ownerB);

        Assert.Equal([mine.Id], (await a.GetJson("/api/payments")).Ids());
        Assert.Equal([theirs.Id], (await b.GetJson("/api/payments")).Ids());
        // Knowing the id is not enough, and the answer does not reveal that it exists.
        await a.GetJson($"/api/payments/{theirs.Id}", HttpStatusCode.NotFound);
        await b.GetJson($"/api/payments/{mine.Id}", HttpStatusCode.NotFound);
        Assert.Empty((await a.GetJson("/api/payments?status=Authorized")).Ids());

        var summaryB = await b.GetJson("/api/dashboard/summary");
        Assert.Equal(0, summaryB.GetProperty("countsByStatus").GetProperty("Captured").GetInt32());
        Assert.Equal(0, summaryB.GetProperty("totals")[0].GetProperty("grossCaptured").GetInt64());
    }

    [Fact]
    public async Task A_merchant_id_sent_by_the_browser_is_ignored()
    {
        using var api = new ApiFactory(db);
        var ownerB = Guid.NewGuid();
        var merchantB = api.AddMerchant("Merchant B", ownerB);
        var a = api.CreateClient();

        a.DefaultRequestHeaders.Add("Idempotency-Key", Idempotency.NewKey());
        var created = await a.PostAsJsonAsync($"/api/payments?merchantId={merchantB}", NewPayment(merchantB));
        var listed = await a.GetJson($"/api/payments?merchantId={merchantB}");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Single(listed.Ids());
        Assert.Empty((await api.ClientFor(ownerB).GetJson("/api/payments")).Ids());
    }

    [Theory]
    [InlineData(MerchantRole.Admin, HttpStatusCode.Created)]
    [InlineData(MerchantRole.Viewer, HttpStatusCode.Forbidden)]
    public async Task Creating_depends_on_the_role_and_reading_does_not(MerchantRole role, HttpStatusCode expected)
    {
        using var api = new ApiFactory(db);
        var member = Guid.NewGuid();
        api.AddMember(api.MerchantId, member, role);
        var payment = api.Add();
        var client = api.ClientFor(member);

        client.DefaultRequestHeaders.Add("Idempotency-Key", Idempotency.NewKey());
        var response = await client.PostAsJsonAsync("/api/payments", NewPayment());

        Assert.Equal(expected, response.StatusCode);
        Assert.Contains(payment.Id, (await client.GetJson("/api/payments")).Ids());
        await client.GetJson($"/api/payments/{payment.Id}");
        await client.GetJson("/api/dashboard/summary");
    }

    [Fact]
    public async Task Onboarding_creates_a_merchant_owned_by_the_caller()
    {
        using var api = new ApiFactory(db);
        var newcomer = api.ClientFor(Guid.NewGuid());
        var before = await newcomer.GetJson("/api/me");

        var response = await newcomer.PostAsJsonAsync("/api/onboarding/merchant", new { name = "  Asha Stores  " });
        var after = await newcomer.GetJson("/api/me");

        Assert.Equal(JsonValueKind.Null, before.GetProperty("merchant").ValueKind);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Asha Stores", after.GetProperty("merchant").GetProperty("name").GetString());
        Assert.Equal("Owner", after.GetProperty("role").GetString());
        Assert.Empty((await newcomer.GetJson("/api/payments")).Ids());
    }

    [Fact]
    public async Task Onboarding_twice_or_at_once_creates_only_one_merchant()
    {
        using var api = new ApiFactory(db);
        var newcomer = api.ClientFor(Guid.NewGuid());

        var responses = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(i => newcomer.PostAsJsonAsync("/api/onboarding/merchant", new { name = $"Shop {i}" })));
        var again = await newcomer.PostAsJsonAsync("/api/onboarding/merchant", new { name = "Another" });

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        // The failed attempts left no orphan merchants behind: the original one plus this one.
        using var context = api.Db();
        Assert.Equal(2, context.Merchants.Count());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Onboarding_needs_a_name(string? name)
    {
        using var api = new ApiFactory(db);

        var response = await api.ClientFor(Guid.NewGuid()).PostAsJsonAsync("/api/onboarding/merchant", new { name });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
