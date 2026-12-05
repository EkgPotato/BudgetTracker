namespace Finance.Api.Configuration;

public sealed class AuthRateLimitOptions
{
    public int PublicEmailRequests { get; init; } = 10;
    public int AuthenticatedEmailRequests { get; init; } = 10;
    public int RecipientDeliveries { get; init; } = 3;
}
