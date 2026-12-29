using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace PayCore.Api.Auth;

public static class SupabaseAuthentication
{
    public static void AddSupabaseAuthentication(this IServiceCollection services, SupabaseSettings settings)
    {
        // Fetches the public keys. Tests replace it to publish their own.
        services.AddSingleton<IDocumentRetriever>(new HttpDocumentRetriever
        {
            RequireHttps = settings.Issuer.StartsWith("https:", StringComparison.OrdinalIgnoreCase)
        });

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        services.AddSingleton<IConfigureOptions<JwtBearerOptions>>(provider =>
            new ConfigureNamedOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                // Keys are cached and refreshed, also when a token names a key we have not seen.
                options.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
                    settings.JwksUrl, new SupabaseKeys(), provider.GetRequiredService<IDocumentRetriever>())
                {
                    AutomaticRefreshInterval = TimeSpan.FromMinutes(10)
                };

                options.MapInboundClaims = false;
                options.IncludeErrorDetails = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = settings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = settings.Audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    ValidateIssuerSigningKey = true,
                    RequireSignedTokens = true,
                    ValidAlgorithms = [SecurityAlgorithms.EcdsaSha256, SecurityAlgorithms.RsaSha256]
                };
                options.Events = new JwtBearerEvents { OnTokenValidated = RequireSignedInUser };
            }));
    }

    /// <summary>A good signature is not enough: the token must belong to a real, signed-in person.</summary>
    private static Task RequireSignedInUser(TokenValidatedContext context)
    {
        var user = context.Principal!;

        if (!Guid.TryParse(user.FindFirst("sub")?.Value, out var id) || id == Guid.Empty
            || user.FindFirst("role")?.Value != "authenticated"
            || string.Equals(user.FindFirst("is_anonymous")?.Value, "true", StringComparison.OrdinalIgnoreCase))
        {
            context.Fail("The token does not identify a signed-in user.");
        }

        return Task.CompletedTask;
    }
}
