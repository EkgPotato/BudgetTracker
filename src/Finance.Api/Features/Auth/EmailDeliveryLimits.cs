using System.Threading.RateLimiting;
using Finance.Api.Configuration.AuthRateLimit;
using Finance.Api.Errors;
using Microsoft.Extensions.Options;

namespace Finance.Api.Features.Auth;

public sealed class EmailDeliveryLimits(IOptions<AuthRateLimitOptions> options) : IDisposable
{
    private readonly PartitionedRateLimiter<(string Recipient, string Kind)> deliveries =
        PartitionedRateLimiter.Create<(string Recipient, string Kind), (string Recipient, string Kind)>(
            key => RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = options.Value.RecipientDeliveries,
                Window = TimeSpan.FromHours(1),
                QueueLimit = 0
            }));

    public bool TryAcquire(string recipient, string kind)
    {
        using var lease = deliveries.AttemptAcquire((recipient.Trim().Normalize().ToUpperInvariant(), kind));
        return lease.IsAcquired;
    }

    public void Require(string recipient, string kind)
    {
        if (!TryAcquire(recipient, kind))
            throw new ApiProblemException(StatusCodes.Status429TooManyRequests, "RateLimitExceeded");
    }

    public void Dispose() => deliveries.Dispose();
}
