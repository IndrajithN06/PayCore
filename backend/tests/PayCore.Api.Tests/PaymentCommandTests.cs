using System.Net;
using System.Net.Http.Json;
using PayCore.Domain.Merchants;
using PayCore.Domain.Payments;
using static PayCore.Api.Tests.Idempotency;

namespace PayCore.Api.Tests;

/// <summary>Authorize and void against the mock bank.</summary>
[Collection(DatabaseCollection.Name)]
public class PaymentCommandTests(PostgresFixture db)
{
    private static Task<HttpResponseMessage> Authorize(HttpClient client, Guid id, string? token = "tok_approve") =>
        client.PostAsJsonAsync($"/api/payments/{id}/authorize", new { cardToken = token });

    private static Task<HttpResponseMessage> Void(HttpClient client, Guid id) =>
        client.PostAsync($"/api/payments/{id}/void", null);

    [Fact]
    public async Task An_approved_authorization_holds_the_full_amount()
    {
        using var api = new ApiFactory(db);
        var payment = api.Add();
        var client = api.CreateClient();

        var response = await Authorize(client, payment.Id);
        var saved = await client.GetJson($"/api/payments/{payment.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Authorized", saved.GetProperty("status").GetString());
        Assert.Equal(200000, saved.GetProperty("outstandingAuthorization").GetInt64());
    }

    [Fact]
    public async Task A_decline_fails_the_payment_and_holds_nothing()
    {
        using var api = new ApiFactory(db);
        var payment = api.Add();

        var response = await Authorize(api.CreateClient(), payment.Id, "tok_decline");
        var body = await response.Json();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Failed", body.GetProperty("status").GetString());
        Assert.Equal("Declined by the mock bank.", body.GetProperty("failureReason").GetString());
        Assert.Equal(0, body.GetProperty("amountAuthorized").GetInt64());
        Assert.Equal("None", body.GetProperty("releaseStatus").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("4111111111111111")]
    public async Task Only_test_tokens_are_accepted(string? token)
    {
        using var api = new ApiFactory(db);
        var payment = api.Add();

        var response = await Authorize(api.CreateClient(), payment.Id, token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(PaymentStatus.Created, Assert.Single(api.All()).Status);
    }

    [Fact]
    public async Task Void_releases_the_whole_hold()
    {
        using var api = new ApiFactory(db);
        var payment = api.Add();
        var client = api.CreateClient();
        await Authorize(client, payment.Id);

        var response = await Void(client, payment.Id);
        var body = await response.Json();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Voided", body.GetProperty("status").GetString());
        Assert.Equal("Released", body.GetProperty("releaseStatus").GetString());
        Assert.Equal(200000, body.GetProperty("amountReleased").GetInt64());
        Assert.Equal(0, body.GetProperty("outstandingAuthorization").GetInt64());
    }

    [Fact]
    public async Task A_command_the_state_does_not_allow_is_a_conflict()
    {
        using var api = new ApiFactory(db);
        var payment = api.Add();
        var client = api.CreateClient();

        var voidTooEarly = await Void(client, payment.Id);
        await Authorize(client, payment.Id);
        var again = await Authorize(client, payment.Id);
        await Void(client, payment.Id);
        var voidAgain = await Void(client, payment.Id);

        Assert.Equal(HttpStatusCode.Conflict, voidTooEarly.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, voidAgain.StatusCode);
        Assert.Equal("application/problem+json", voidAgain.Content.Headers.ContentType?.MediaType);
    }

    /// <summary>
    /// Both requests read the payment before either saves, so the loser is caught
    /// by the row version and not by the state check.
    /// </summary>
    [Fact]
    public async Task Of_two_commands_saving_at_once_one_gets_409_not_500()
    {
        using var api = new ApiFactory(db);
        var payment = api.Add();
        var client = api.CreateClient();
        await using var gate = await Gate.CloseAsync(api, "AFTER UPDATE ON paycore.payments");

        var approve = Authorize(client, payment.Id);
        await gate.WaitForBlockedAsync(1);
        var decline = Authorize(client, payment.Id, "tok_decline");
        await gate.WaitForBlockedAsync(2);
        await gate.OpenAsync();

        Assert.Equal(HttpStatusCode.OK, (await approve).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await decline).StatusCode);
        Assert.Equal(PaymentStatus.Authorized, Assert.Single(api.All()).Status);
    }

    [Fact]
    public async Task Another_merchants_payment_cannot_be_touched()
    {
        using var api = new ApiFactory(db);
        var other = Guid.NewGuid();
        api.AddMerchant("Other Shop", other);
        var payment = api.Add();
        var intruder = api.ClientFor(other);

        var authorize = await Authorize(intruder, payment.Id);
        var cancel = await Void(intruder, payment.Id);

        Assert.Equal(HttpStatusCode.NotFound, authorize.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, cancel.StatusCode);
        Assert.Equal(PaymentStatus.Created, Assert.Single(api.All()).Status);
    }

    [Fact]
    public async Task A_viewer_cannot_authorize_or_void()
    {
        using var api = new ApiFactory(db);
        var viewer = Guid.NewGuid();
        api.AddMember(api.MerchantId, viewer, MerchantRole.Viewer);
        var payment = api.Add();

        var authorize = await Authorize(api.ClientFor(viewer), payment.Id);
        var cancel = await Void(api.ClientFor(viewer), payment.Id);

        Assert.Equal(HttpStatusCode.Forbidden, authorize.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, cancel.StatusCode);
    }
}
