using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Protocols;
using PayCore.Api.Auth;

namespace PayCore.Api.Tests;

public class ConfigurationTests
{
    private static IConfiguration With(string? url) =>
        new ConfigurationBuilder().AddInMemoryCollection([new("Supabase:Url", url)]).Build();

    [Fact]
    public void Builds_the_issuer_and_key_address_from_the_project_url()
    {
        var settings = SupabaseSettings.Read(With("https://abc.supabase.co/"), isDevelopment: false);

        Assert.Equal("https://abc.supabase.co/auth/v1", settings.Issuer);
        Assert.Equal("https://abc.supabase.co/auth/v1/.well-known/jwks.json", settings.JwksUrl);
        Assert.Equal("authenticated", settings.Audience);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("not a url", true)]
    [InlineData("http://abc.supabase.co", true)]
    [InlineData("http://localhost:54321", false)]
    public void Missing_or_insecure_settings_stop_startup(string? url, bool isDevelopment)
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => SupabaseSettings.Read(With(url), isDevelopment));

        Assert.Contains("Supabase:Url", error.Message);
    }

    [Fact]
    public async Task A_project_without_published_keys_is_explained()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new SupabaseKeys().GetConfigurationAsync("x", new EmptyKeys(), CancellationToken.None));

        Assert.Contains("asymmetric", error.Message);
    }

    private sealed class EmptyKeys : IDocumentRetriever
    {
        public Task<string> GetDocumentAsync(string address, CancellationToken cancel) =>
            Task.FromResult("""{ "keys": [] }""");
    }
}
