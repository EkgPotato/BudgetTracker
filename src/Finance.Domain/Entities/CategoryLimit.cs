namespace Finance.Domain.Entities;

public sealed class CategoryLimit
{
    public Guid BudgetSpaceId { get; set; }
    public Guid CategoryId { get; set; }
    public Category? Category { get; set; }
    public DateOnly Month { get; set; }
    public decimal Planned { get; set; }
    public string? Description { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}
