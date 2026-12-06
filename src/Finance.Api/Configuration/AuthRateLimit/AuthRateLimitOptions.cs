namespace Finance.Api.Configuration.AuthRateLimit;

/// <summary>Defines request and delivery limits for authentication-related emails.</summary>
public sealed class AuthRateLimitOptions
{
    /// <summary>Gets the maximum number of authenticated email requests per user in 15 minutes.</summary>
    public int AuthenticatedEmailRequests { get; init; } = 10;

    /// <summary>Gets the maximum number of public email requests per IP address in 15 minutes.</summary>
    public int PublicEmailRequests { get; init; } = 10;

    /// <summary>Gets the hourly delivery limit per recipient and message kind.</summary>
    public int RecipientDeliveries { get; init; } = 3;
}