using System.ComponentModel.DataAnnotations;
using Finance.Api.Validators;
namespace Finance.Api.Features.Transfers;

public sealed record TransferRequest(
    Guid SourceAccountId,
    Guid DestinationAccountId,
    decimal Amount,
    DateOnly OccurredOn,
    string? Description,
    bool ShareNote = false) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Amount <= 0 || !InputLimits.IsValidAmount(Amount) ||
                Description?.Length > InputLimits.DescriptionLength || OccurredOn == default ||
                SourceAccountId == DestinationAccountId)
            yield return InputLimits.Error("transfer", "TransferInvalid");
    }
}
