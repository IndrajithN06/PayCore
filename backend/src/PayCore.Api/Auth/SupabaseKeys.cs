using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace PayCore.Api.Auth;

/// <summary>
/// Turns the project's published public keys (JWKS) into keys that can check a
/// token's signature. The private key never leaves Supabase.
/// </summary>
public class SupabaseKeys : IConfigurationRetriever<OpenIdConnectConfiguration>
{
    public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(
        string address, IDocumentRetriever retriever, CancellationToken cancel)
    {
        var keys = new JsonWebKeySet(await retriever.GetDocumentAsync(address, cancel)).GetSigningKeys();
        if (keys.Count == 0)
        {
            throw new InvalidOperationException(
                "The Supabase project publishes no signing keys. Switch it to asymmetric JWT "
                + "signing keys (ES256); the legacy shared secret is not supported.");
        }

        var configuration = new OpenIdConnectConfiguration();
        foreach (var key in keys)
        {
            configuration.SigningKeys.Add(key);
        }

        return configuration;
    }
}
