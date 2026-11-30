using Finance.Domain.Enums;

namespace Finance.Domain.Entities;

public sealed class BudgetSpaceInvitation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BudgetSpaceId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string TokenHash { get; set; } = string.Empty;
    public BudgetSpaceRole Role { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
}
