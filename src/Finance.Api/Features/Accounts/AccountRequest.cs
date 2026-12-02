using System.ComponentModel.DataAnnotations;
using Finance.Api.Validators;
using Finance.Domain.Enums;

namespace Finance.Api.Features.Accounts;

public sealed record AccountRequest(
    Guid BudgetSpaceId,
    string? Name,
    AccountType Type,
    decimal? OpeningBalance,
    DateOnly? OpeningBalanceDate,
    string? Description = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!InputLimits.IsValidName(Name) || Description?.Length > InputLimits.DescriptionLength ||
                Type is not (AccountType.Bank or AccountType.Savings) ||
                (OpeningBalance is decimal amount && !InputLimits.IsValidAmount(amount)))
            yield return InputLimits.Error("account", "AccountInvalid");
    }
}
