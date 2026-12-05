using Finance.Domain.Enums;

namespace Finance.Domain.Entities;

public sealed class RecurringBillRevision
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BillId { get; set; }
    public RecurringBill? Bill { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public Guid AccountId { get; set; }
    public Account? Account { get; set; }
    public Guid CategoryId { get; set; }
    public Category? Category { get; set; }
    public BillFrequency Frequency { get; set; }
    public DateOnly FirstDueOn { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveUntil { get; set; }
}
