using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace PayCore.Api.Tests;

[Collection(DatabaseCollection.Name)]
public class HardeningTests(PostgresFixture db)
{
    private static object NewPayment => new { orderId = Guid.NewGuid(), amount = 100, currency = "INR" };

    private static ApiFactory Limited(PostgresFixture db, int reads = 2, int writes = 1, int anonymous = 2)
    {
        var api = new ApiFactory(db);
        api.Settings["RateLimits:Reads"] = $"{reads}";
        api.Settings["RateLimits:Writes"] = $"{writes}";
        api.Settings["RateLimits:Anonymous"] = $"{anonymous}";
        return api;
    }

    private static async Task<HttpStatusCode> Get(HttpClient client, string url, string? forwardedFor = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (forwardedFor is not null)
        {
            request.Headers.Add("X-Forwarded-For", forwardedFor);
        }
        return (await client.SendAsync(request)).StatusCode;
    }

    [Theory]
    [InlineData("/api/payments")] // 200
    [InlineData("/api/payments/019f0000-0000-7000-8000-000000000001")] // 404
    [InlineData("/api/payments?page=0")] // 400
    [InlineData("/health")]
    public async Task Every_response_has_the_security_headers(string url)
    {
        using var api = new ApiFactory(db);

        var response = await api.CreateClient().GetAsync(url);

        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Theory]
    [InlineData("Production", true)]
    [InlineData("Development", false)]
    public async Task Https_only_is_announced_outside_Development(string environment, bool expected)
    {
        using var api = new ApiFactory(db, environment);
        // HSTS is not sent for localhost, so use another host name.
        var client = api.CreateClient(new() { BaseAddress = new Uri("https://api.example.test") });

        var response = await client.GetAsync("/health");

        Assert.Equal(expected, response.Headers.Contains("Strict-Transport-Security"));
    }

    [Fact]
    public void Request_bodies_are_limited()
    {
        using var api = new ApiFactory(db);

        var kestrel = api.Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value;

        Assert.Equal(16 * 1024, kestrel.Limits.MaxRequestBodySize);
    }

    [Fact]
    public async Task Too_many_reads_get_429_with_a_time_to_wait()
    {
        using var api = Limited(db);
        var client = api.CreateClient();

        await client.GetAsync("/api/payments");
        await client.GetAsync("/api/payments");
        var third = await client.GetAsync("/api/payments");

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.True(int.Parse(third.Headers.GetValues("Retry-After").Single()) is > 0 and <= 60);
        Assert.Equal("application/problem+json", third.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Writes_have_their_own_tighter_limit_and_a_refused_write_changes_nothing()
    {
        using var api = Limited(db);
        var client = api.CreateClient();

        // The same key each time: a replay counts against the limit like any other write.
        client.DefaultRequestHeaders.Add("Idempotency-Key", "rate-limit-test");
        var first = await client.PostAsJsonAsync("/api/payments", NewPayment);
        var second = await client.PostAsJsonAsync("/api/payments", NewPayment);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Single(api.All());
        Assert.Equal(HttpStatusCode.OK, await Get(client, "/api/payments"));
    }

    [Fact]
    public async Task One_users_limit_does_not_affect_another()
    {
        using var api = Limited(db, reads: 1);
        var other = Guid.NewGuid();
        api.AddMerchant("Other", other);

        await Get(api.CreateClient(), "/api/payments");

        Assert.Equal(HttpStatusCode.TooManyRequests, await Get(api.CreateClient(), "/api/payments"));
        Assert.Equal(HttpStatusCode.OK, await Get(api.ClientFor(other), "/api/payments"));
    }

    [Fact]
    public async Task Callers_without_a_token_are_limited_too()
    {
        using var api = Limited(db);
        var client = api.AnonymousClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await Get(client, "/api/payments"));
        Assert.Equal(HttpStatusCode.Unauthorized, await Get(client, "/api/payments"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Get(client, "/api/payments"));
    }

    [Fact]
    public async Task The_liveness_check_is_never_limited()
    {
        using var api = Limited(db, anonymous: 1);
        var client = api.AnonymousClient();

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, await Get(client, "/health"));
        }
    }

    [Fact]
    public async Task A_forged_forwarded_address_is_ignored_by_default()
    {
        using var api = Limited(db, anonymous: 1);
        var client = api.AnonymousClient();

        await Get(client, "/api/payments", "203.0.113.1");

        Assert.Equal(HttpStatusCode.TooManyRequests, await Get(client, "/api/payments", "203.0.113.2"));
    }

    [Fact]
    public async Task Behind_a_trusted_proxy_each_address_is_counted_and_only_the_last_entry_counts()
    {
        using var api = Limited(db, anonymous: 1);
        api.Settings["ForwardedHeaders:Enabled"] = "true";
        var client = api.AnonymousClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await Get(client, "/api/payments", "203.0.113.1"));
        Assert.Equal(HttpStatusCode.Unauthorized, await Get(client, "/api/payments", "203.0.113.2"));
        // The caller added a made-up first entry; the proxy's entry is the last one.
        Assert.Equal(
            HttpStatusCode.TooManyRequests, await Get(client, "/api/payments", "198.51.100.9, 203.0.113.2"));
    }

    [Fact]
    public async Task Ready_when_the_database_answers()
    {
        using var api = new ApiFactory(db);

        var response = await api.AnonymousClient().GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Not_ready_without_a_database_and_it_does_not_say_why()
    {
        using var api = new ApiFactory(db, database: "no_such_database");
        var client = api.AnonymousClient();

        var response = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
        // The process itself is still alive.
        Assert.Equal(HttpStatusCode.OK, await Get(client, "/health"));
    }
}
