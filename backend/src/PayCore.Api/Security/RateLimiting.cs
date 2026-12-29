using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace PayCore.Api.Security;

/// <summary>Requests allowed per minute.</summary>
public class RateLimitSettings
{
    public const string Section = "RateLimits";

    /// <summary>Reads by one signed-in user.</summary>
    public int Reads { get; set; } = 120;

    /// <summary>Changes by one signed-in user, or by one address.</summary>
    public int Writes { get; set; } = 20;

    /// <summary>Reads from one address without a valid token.</summary>
    public int Anonymous { get; set; } = 60;
}

/// <summary>
/// Stops one caller from taking all of a small server. Counts are kept in this
/// process, which is enough for a single instance.
/// </summary>
public static class RateLimiting
{
    public static void AddApiRateLimiting(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(wait.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }
                return ValueTask.CompletedTask;
            };
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(Partition);
        });

    private static RateLimitPartition<string> Partition(HttpContext context)
    {
        var settings = context.RequestServices.GetRequiredService<IConfiguration>()
            .GetSection(RateLimitSettings.Section).Get<RateLimitSettings>() ?? new RateLimitSettings();

        // Only a verified token sets this, so a caller cannot choose their own bucket.
        var user = context.User.FindFirst("sub")?.Value;
        var reading = HttpMethods.IsGet(context.Request.Method)
            || HttpMethods.IsHead(context.Request.Method)
            || HttpMethods.IsOptions(context.Request.Method);
        var caller = user is null
            ? $"ip:{context.Connection.RemoteIpAddress}"
            : $"user:{user}";
        var limit = !reading ? settings.Writes : user is null ? settings.Anonymous : settings.Reads;

        return RateLimitPartition.GetFixedWindowLimiter(
            $"{caller}:{(reading ? "read" : "write")}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    }
}
