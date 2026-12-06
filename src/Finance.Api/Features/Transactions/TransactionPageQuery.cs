using System.ComponentModel.DataAnnotations;
using Finance.Api.Validators;
using Finance.Domain.Enums;

namespace Finance.Api.Features.Transactions;

public sealed class TransactionPageQuery : IValidatableObject
{
    public Guid? BudgetSpaceId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public TransactionKind[] Kinds { get; init; } = [];
    public Guid[] AccountIds { get; init; } = [];
    public Guid[] CategoryIds { get; init; } = [];
    public int Offset { get; init; }
    public int Limit { get; init; } = 25;
    public TransactionSortColumn? SortBy { get; init; }
    public TransactionSortDirection? SortDirection { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Offset < 0 || Limit is < 1 or > 100 || From > To || Kinds.Any(kind => !Enum.IsDefined(kind)))
            yield return InputLimits.Error("page", "TransactionPageInvalid");

        if (SortBy.HasValue != SortDirection.HasValue ||
            (SortBy is { } column && !Enum.IsDefined(column)) ||
            (SortDirection is { } direction && !Enum.IsDefined(direction)))
            yield return InputLimits.Error("sortBy", "TransactionSortInvalid");
    }
}

public enum TransactionSortColumn { Kind, Category, Subcategory, Account, Date, Amount }
public enum TransactionSortDirection { Descending, Ascending }
