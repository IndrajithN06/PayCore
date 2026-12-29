namespace PayCore.Api.Security;

public static class SecurityHeaders
{
    /// <summary>Requests to this API are small; anything larger is not a real client.</summary>
    public const int MaxRequestBodyBytes = 16 * 1024;

    /// <summary>
    /// Added as each response is sent, so error responses get them too.
    /// </summary>
    public static void UseSecurityHeaders(this WebApplication app) =>
        app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                // Payment data must not be kept by browsers or anything in between.
                headers.CacheControl = "no-store";
                // Do not let a browser guess that a JSON response is a web page.
                headers.XContentTypeOptions = "nosniff";
                headers.XFrameOptions = "DENY";
                headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
                headers["Referrer-Policy"] = "no-referrer";
                return Task.CompletedTask;
            });
            return next(context);
        });
}
