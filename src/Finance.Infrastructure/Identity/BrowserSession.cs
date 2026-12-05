namespace Finance.Infrastructure.Identity;

public sealed class BrowserSession
{
    public required string KeyHash { get; init; }
    public required string UserId { get; init; }
    public DateTimeOffset ExpiresAtUtc { get; init; }
}
