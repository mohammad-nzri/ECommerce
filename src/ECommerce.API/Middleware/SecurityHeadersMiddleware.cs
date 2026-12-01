namespace ECommerce.API.Middleware;

/// <summary>
/// Adds browser security headers to every response. The REST API gets a policy that allows nothing,
/// the admin panel one that allows its own files, the Bootstrap CDN and inline style attributes, and
/// Swagger UI (Development or when enabled) one that allows its inline bootstrap script.
/// </summary>
public sealed class SecurityHeadersMiddleware
{
    internal const string ApiPolicy = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

    internal const string AdminPolicy =
        "default-src 'self'; script-src 'self' https://cdn.jsdelivr.net; " +
        "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; font-src 'self' https://cdn.jsdelivr.net; " +
        "img-src 'self' https: data:; connect-src 'self'; object-src 'none'; " +
        "frame-ancestors 'none'; base-uri 'self'; form-action 'self'";

    internal const string SwaggerPolicy =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data:; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'";

    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public Task InvokeAsync(HttpContext context)
    {
        var policy = PolicyFor(context.Request.Path);
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Cross-Origin-Opener-Policy"] = "same-origin";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
            headers.ContentSecurityPolicy = policy;
            return Task.CompletedTask;
        });

        return _next(context);
    }

    internal static string PolicyFor(PathString path)
    {
        if (path.StartsWithSegments("/admin") || path.StartsWithSegments("/_content"))
            return AdminPolicy;

        if (path.StartsWithSegments("/swagger"))
            return SwaggerPolicy;

        return ApiPolicy;
    }
}
