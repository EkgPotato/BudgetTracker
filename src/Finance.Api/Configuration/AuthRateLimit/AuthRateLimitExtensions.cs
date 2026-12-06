using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Finance.Api.Features.Auth;
using Finance.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Finance.Api.Configuration.AuthRateLimit;

/// <summary>Registers authentication request and email delivery rate limits.</summary>
public static class AuthRateLimitExtensions
{
    /// <summary>Configures validated limits and registers their policies and delivery limiter.</summary>
    public static IServiceCollection AddAuthRateLimits(this IServiceCollection services)
    {
        services.AddOptions<AuthRateLimitOptions>().BindConfiguration(ConfigurationStrings.AuthRateLimits)
            .Validate(limits => limits is { PublicEmailRequests: > 0, AuthenticatedEmailRequests: > 0, RecipientDeliveries: > 0 },
                ConfigurationStrings.AuthRateLimitsInvalid).ValidateOnStart();
        services.AddSingleton<EmailDeliveryLimits>();
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (rejection, token) =>
            {
                if (rejection.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    rejection.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                await rejection.HttpContext.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Detail = ValidationMessages.Get(ConfigurationStrings.RateLimitExceeded),
                    Extensions = { [ConfigurationStrings.Code] = ConfigurationStrings.RateLimitExceeded }
                }, options: null, contentType: "application/problem+json", cancellationToken: token);
            };
            options.AddPolicy(ConfigurationStrings.LoginPolicy, LimitAuthAttempts);
            options.AddPolicy(ConfigurationStrings.ResetLinkPolicy, LimitAuthAttempts);
            options.AddPolicy(ConfigurationStrings.PublicEmailPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                ClientAddress(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = context.RequestServices.GetRequiredService<IOptions<AuthRateLimitOptions>>().Value.PublicEmailRequests,
                    Window = TimeSpan.FromMinutes(15),
                    QueueLimit = 0
                }));
            options.AddPolicy(ConfigurationStrings.AuthenticatedEmailPolicy, context =>
            {
                var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (userId is null)
                {
                    return RateLimitPartition.GetNoLimiter(ConfigurationStrings.Anonymous);
                }

                return RateLimitPartition.GetFixedWindowLimiter(userId, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = context.RequestServices.GetRequiredService<IOptions<AuthRateLimitOptions>>().Value.AuthenticatedEmailRequests,
                    Window = TimeSpan.FromMinutes(15),
                    QueueLimit = 0
                });
            });
        });
        return services;
    }

    /// <summary>Returns the normalized client IP address or a fallback when it is unavailable.</summary>
    private static string ClientAddress(HttpContext context) => context.Connection.RemoteIpAddress?.MapToIPv6().ToString()
        ?? ConfigurationStrings.Unknown;

    /// <summary>Creates the per-address limit used for authentication attempts.</summary>
    private static RateLimitPartition<string> LimitAuthAttempts(HttpContext context) => RateLimitPartition.GetFixedWindowLimiter(
        ClientAddress(context),
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 20,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        });
}