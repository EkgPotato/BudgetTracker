using Finance.Domain.Enums;

namespace Finance.Domain.Entities;

public sealed class RecurringBillOccurrence
{
    public Guid BillId { get; set; }
    public DateOnly DueOn { get; set; }
    public Guid RevisionId { get; set; }
    public RecurringBillRevision? Revision { get; set; }
    public BillOccurrenceStatus Status { get; set; }
    public Guid? TransactionId { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public Guid? DecisionVersion { get; set; }
}
