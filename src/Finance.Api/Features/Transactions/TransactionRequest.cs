using System.ComponentModel.DataAnnotations;
using Finance.Api.Validators;
using Finance.Domain.Enums;

namespace Finance.Api.Features.Transactions;

public sealed record TransactionRequest(
    Guid AccountId,
    Guid CategoryId,
    TransactionKind Kind,
    decimal Amount,
    DateOnly OccurredOn,
    string? Description,
    Guid? Version = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Amount <= 0 || !InputLimits.IsValidAmount(Amount) ||
                Description?.Length > InputLimits.DescriptionLength || OccurredOn == default ||
                Kind is not (TransactionKind.Income or TransactionKind.Expense))
            yield return InputLimits.Error("transaction", "TransactionInvalid");
    }
}
