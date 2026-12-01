namespace ECommerce.Web.Common.Security;

/// <summary>
/// Names of the rate limiter policies registered by the API host and shared with the admin panel.
/// </summary>
public static class RateLimitPolicies
{
    /// <summary>
    /// Per-IP limit for anything that checks a password or a refresh token (API auth endpoints and
    /// the admin login form). Configured with RateLimiting:AuthPermitLimit (requests per minute).
    /// </summary>
    public const string Auth = "auth";
}
