namespace PayCore.Api.Auth;

/// <summary>Where tokens come from and who they are meant for.</summary>
public record SupabaseSettings(string Issuer, string Audience)
{
    public string JwksUrl => $"{Issuer}/.well-known/jwks.json";

    /// <summary>Reads the settings, stopping startup with a clear message if one is missing.</summary>
    public static SupabaseSettings Read(IConfiguration configuration, bool isDevelopment)
    {
        var url = Required(configuration, "Supabase:Url", "Supabase__Url").TrimEnd('/');

        // Plain HTTP is allowed only for a stand-in on this machine during development.
        if (!Uri.TryCreate(url, UriKind.Absolute, out var parsed)
            || (parsed.Scheme != Uri.UriSchemeHttps && !(isDevelopment && parsed.IsLoopback)))
        {
            throw new InvalidOperationException(
                "Supabase:Url must be an https address such as https://<project-ref>.supabase.co.");
        }

        var audience = configuration["Supabase:Audience"];
        return new SupabaseSettings(
            $"{url}/auth/v1", string.IsNullOrWhiteSpace(audience) ? "authenticated" : audience);
    }

    public static string Required(IConfiguration configuration, string key, string variable)
    {
        var value = configuration[key];
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException(
                $"Missing setting '{key}'. Set it with 'dotnet user-secrets set \"{key}\" <value>' "
                + $"or the environment variable {variable}. See docs/setup-supabase.md.")
            : value;
    }
}
