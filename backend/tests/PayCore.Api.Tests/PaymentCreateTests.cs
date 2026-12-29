using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using PayCore.Domain.Payments;

namespace PayCore.Api.Tests;

[Collection(DatabaseCollection.Name)]
public class PaymentCreateTests(PostgresFixture db)
{
    private const string OrderId = "3f1c9a52-7b0e-4c55-9a1d-2b6f0e8c4d11";

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private static string Body(string amount = "200000", string currency = "\"INR\"", string orderId = $"\"{OrderId}\"") =>
        $$"""{ "orderId": {{orderId}}, "amount": {{amount}}, "currency": {{currency}} }""";

    [Fact]
    public async Task Creates_a_payment_in_Created_with_no_money_moved()
    {
        using var api = new ApiFactory(db);
        var client = api.CreateClient();

        var response = await client.PostAsync("/api/payments", Json(Body()));
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = created.GetProperty("id").GetGuid();
        Assert.Equal($"/api/payments/{id}", response.Headers.Location?.OriginalString);

        var payment = Assert.Single(api.All());
        Assert.Equal(id, payment.Id);
        Assert.Equal(Guid.Parse(OrderId), payment.OrderId);
        Assert.Equal(200000, payment.Amount);
        Assert.Equal(PaymentStatus.Created, payment.Status);
        Assert.Equal(ReleaseStatus.None, payment.ReleaseStatus);
        Assert.Equal(0, payment.AmountAuthorized);
        Assert.Equal(0, payment.AmountCaptured);
        Assert.Empty(payment.CaptureAttempts);

        var detail = await client.GetJson(response.Headers.Location!.OriginalString);
        Assert.Equal("Created", detail.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(9_007_199_254_740_991)]
    public async Task Accepts_the_smallest_and_largest_amount(long amount)
    {
        using var api = new ApiFactory(db);

        var response = await api.CreateClient().PostAsync("/api/payments", Json(Body(amount: $"{amount}")));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("0", "\"INR\"", $"\"{OrderId}\"", "amount")]
    [InlineData("-1", "\"INR\"", $"\"{OrderId}\"", "amount")]
    [InlineData("9007199254740992", "\"INR\"", $"\"{OrderId}\"", "amount")]
    [InlineData("null", "\"INR\"", $"\"{OrderId}\"", "amount")]
    [InlineData("100", "\"USD\"", $"\"{OrderId}\"", "currency")]
    [InlineData("100", "\"inr\"", $"\"{OrderId}\"", "currency")]
    [InlineData("100", "null", $"\"{OrderId}\"", "currency")]
    [InlineData("100", "\"INR\"", "null", "orderId")]
    [InlineData("100", "\"INR\"", "\"00000000-0000-0000-0000-000000000000\"", "orderId")]
    public async Task Rejects_an_invalid_field_and_stores_nothing(
        string amount, string currency, string orderId, string field)
    {
        using var api = new ApiFactory(db);

        var response = await api.CreateClient().PostAsync("/api/payments", Json(Body(amount, currency, orderId)));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([field], problem.GetProperty("errors").Names());
        Assert.Empty(api.All());
    }

    [Theory]
    [InlineData("Testing", "not json")]
    [InlineData("Testing", """{ "orderId": "abc", "amount": 100, "currency": "INR" }""")]
    [InlineData("Testing", """{ "amount": 10.5 }""")]
    [InlineData("Development", "not json")]
    [InlineData("Testing", "")]
    public async Task Unreadable_body_returns_400_without_internal_details(string environment, string body)
    {
        using var api = new ApiFactory(db, environment);
        var client = api.CreateClient();
        var before = api.All().Count;

        var response = await client.PostAsync("/api/payments", Json(body));
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("Exception", text);
        Assert.Equal(before, api.All().Count);
    }

    [Fact]
    public async Task The_same_request_twice_creates_two_payments()
    {
        using var api = new ApiFactory(db);
        var client = api.CreateClient();

        await client.PostAsync("/api/payments", Json(Body()));
        await client.PostAsync("/api/payments", Json(Body()));

        // Known, temporary: idempotency keys arrive with the database work.
        Assert.Equal(2, api.All().Count);
    }
}
