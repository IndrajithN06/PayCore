using Microsoft.AspNetCore.HttpOverrides;

namespace PayCore.Api.Security;

/// <summary>
/// A host such as Render puts a proxy in front of the app. The proxy passes the
/// caller's address and scheme in <c>X-Forwarded-*</c> headers.
/// </summary>
public static class ProxyHeaders
{
    public const string Setting = "ForwardedHeaders:Enabled";

    /// <summary>
    /// Off unless a host turns it on. Anyone can send these headers, so they are
    /// only believable when a proxy we trust is certain to be in front.
    /// </summary>
    public static void UseProxyHeaders(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>(Setting))
        {
            return;
        }

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            // Only the last entry, the one our own proxy added. Earlier ones came from the caller.
            ForwardLimit = 1
        };
        // The host does not publish its proxy addresses, so the list cannot be used.
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();

        app.UseForwardedHeaders(options);
    }
}
