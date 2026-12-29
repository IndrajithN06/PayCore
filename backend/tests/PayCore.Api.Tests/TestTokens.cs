using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Tokens;

namespace PayCore.Api.Tests;

/// <summary>Plays the part of Supabase: holds a signing key and issues tokens.</summary>
public static class TestTokens
{
    public const string ProjectUrl = "https://test-project.supabase.co";
    public const string Issuer = ProjectUrl + "/auth/v1";

    private static readonly ECDsaSecurityKey Key = NewKey("test-key");

    public static ECDsaSecurityKey NewKey(string id) =>
        new(ECDsa.Create(ECCurve.NamedCurves.nistP256)) { KeyId = id };

    public static string For(
        Guid userId,
        string issuer = Issuer,
        string audience = "authenticated",
        string role = "authenticated",
        DateTime? expires = null,
        SecurityKey? key = null,
        bool anonymous = false,
        bool subject = true)
    {
        var claims = new Dictionary<string, object> { ["role"] = role, ["is_anonymous"] = anonymous };
        if (subject)
        {
            claims["sub"] = userId.ToString();
        }

        var end = expires ?? DateTime.UtcNow.AddHours(1);
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Claims = claims,
            IssuedAt = end.AddHours(-1),
            NotBefore = end.AddHours(-1),
            Expires = end,
            SigningCredentials = new SigningCredentials(key ?? Key, SecurityAlgorithms.EcdsaSha256)
        });
    }

    /// <summary>Serves the public half of the key, as the project's JWKS address would.</summary>
    public sealed class Jwks : IDocumentRetriever
    {
        public Task<string> GetDocumentAsync(string address, CancellationToken cancel)
        {
            Assert.Equal(Issuer + "/.well-known/jwks.json", address);
            var point = Key.ECDsa.ExportParameters(includePrivateParameters: false).Q;

            return Task.FromResult(JsonSerializer.Serialize(new
            {
                keys = new[]
                {
                    new
                    {
                        kty = "EC", crv = "P-256", alg = "ES256", use = "sig", kid = Key.KeyId,
                        x = Base64UrlEncoder.Encode(point.X), y = Base64UrlEncoder.Encode(point.Y)
                    }
                }
            }));
        }
    }
}
