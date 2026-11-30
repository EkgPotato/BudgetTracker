using Finance.Domain.Enums;

namespace Finance.Domain.Entities;

public sealed class BudgetSpaceMember
{
    public Guid BudgetSpaceId { get; set; }
    public BudgetSpace? BudgetSpace { get; set; }
    public string UserId { get; set; } = string.Empty;
    public BudgetSpaceRole Role { get; set; }
}
