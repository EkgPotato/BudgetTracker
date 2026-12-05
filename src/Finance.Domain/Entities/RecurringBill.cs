namespace Finance.Domain.Entities;

public sealed class RecurringBill
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BudgetSpaceId { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public bool IsEnded { get; set; }
}
