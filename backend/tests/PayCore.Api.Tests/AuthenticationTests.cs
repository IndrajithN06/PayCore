using System.Net;
using System.Text;

namespace PayCore.Api.Tests;

[Collection(DatabaseCollection.Name)]
public class AuthenticationTests(PostgresFixture db)
{
    private static readonly string[] Protected =
        ["/api/payments", "/api/payments/019f0000-0000-7000-8000-000000000001", "/api/dashboard/summary", "/api/me"];

    private static async Task<HttpStatusCode[]> Call(ApiFactory api, string? authorization)
    {
        var client = api.AnonymousClient();
        if (authorization is not null)
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", authorization);
        }

        var codes = new List<HttpStatusCode>();
        foreach (var url in Protected)
        {
            codes.Add((await client.GetAsync(url)).StatusCode);
        }
        foreach (var url in new[] { "/api/payments", "/api/onboarding/merchant" })
        {
            var body = new StringContent("{}", Encoding.UTF8, "application/json");
            codes.Add((await client.PostAsync(url, body)).StatusCode);
        }

        return codes.Distinct().ToArray();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Bearer not-a-token")]
    [InlineData("Basic dXNlcjpwYXNz")]
    public async Task Missing_or_malformed_token_is_401_everywhere(string? authorization)
    {
        using var api = new ApiFactory(db);

        Assert.Equal([HttpStatusCode.Unauthorized], await Call(api, authorization));
    }

    public static TheoryData<string> BadTokens() =>
    [
        "expired", "wrong issuer", "wrong audience", "another key", "same key id, another key",
        "anon role", "anonymous user", "no subject", "unsigned", "shared secret", "tampered"
    ];

    [Theory]
    [MemberData(nameof(BadTokens))]
    public async Task Bad_token_is_401_even_for_a_real_member(string problem)
    {
        using var api = new ApiFactory(db);
        var user = api.OwnerId;
        var good = TestTokens.For(user);

        var token = problem switch
        {
            "expired" => TestTokens.For(user, expires: DateTime.UtcNow.AddMinutes(-5)),
            "wrong issuer" => TestTokens.For(user, issuer: "https://other.supabase.co/auth/v1"),
            "wrong audience" => TestTokens.For(user, audience: "anon"),
            "another key" => TestTokens.For(user, key: TestTokens.NewKey("unknown-key")),
            "same key id, another key" => TestTokens.For(user, key: TestTokens.NewKey("test-key")),
            "anon role" => TestTokens.For(user, role: "anon"),
            "anonymous user" => TestTokens.For(user, anonymous: true),
            "no subject" => TestTokens.For(user, subject: false),
            "unsigned" => Unsigned(good),
            "shared secret" => SharedSecret(good),
            _ => good[..^6] + (good.EndsWith("AAAAAA") ? "BBBBBB" : "AAAAAA")
        };

        Assert.Equal([HttpStatusCode.Unauthorized], await Call(api, $"Bearer {token}"));
    }

    [Fact]
    public async Task Valid_token_is_accepted_and_401_reveals_nothing()
    {
        using var api = new ApiFactory(db);

        var accepted = await api.CreateClient().GetAsync("/api/payments");
        var client = api.AnonymousClient();
        client.DefaultRequestHeaders.Authorization =
            ApiFactory.Bearer(TestTokens.For(api.OwnerId, expires: DateTime.UtcNow.AddMinutes(-5)));
        var rejected = await client.GetAsync("/api/payments");

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal("Bearer", rejected.Headers.WwwAuthenticate.ToString());
        Assert.DoesNotContain("expired", await rejected.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Health_is_public()
    {
        using var api = new ApiFactory(db);

        Assert.Equal(HttpStatusCode.OK, (await api.AnonymousClient().GetAsync("/health")).StatusCode);
    }

    private static string Encode(string json) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string Unsigned(string token) =>
        $"{Encode("""{"alg":"none","typ":"JWT"}""")}.{token.Split('.')[1]}.";

    private static string SharedSecret(string token)
    {
        var content = $"{Encode("""{"alg":"HS256","typ":"JWT","kid":"test-key"}""")}.{token.Split('.')[1]}";
        using var hmac = new System.Security.Cryptography.HMACSHA256(new byte[32]);
        var signature = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(content)))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"{content}.{signature}";
    }
}
