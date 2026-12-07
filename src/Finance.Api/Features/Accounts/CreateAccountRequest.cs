using System.ComponentModel.DataAnnotations;
using Finance.Api.Validators;
using Finance.Domain.Enums;

namespace Finance.Api.Features.Accounts;

/// <summary>Contains the data required to create an account and its optional opening balance.</summary>
/// <param name="BudgetSpaceId">The budget space that owns the account.</param>
/// <param name="Name">The account name.</param>
/// <param name="Type">The account type.</param>
/// <param name="OpeningBalance">The optional initial balance.</param>
/// <param name="OpeningBalanceDate">The optional date of the opening balance.</param>
/// <param name="Description">The optional account description.</param>
public sealed record CreateAccountRequest(
    Guid BudgetSpaceId,
    string? Name,
    AccountType Type,
    decimal? OpeningBalance,
    DateOnly? OpeningBalanceDate,
    string? Description = null) : IValidatableObject
{
    /// <summary>Returns field-specific errors for invalid account creation values.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var error in AccountRequestValidation.Validate(Name, Type, Description))
        {
            yield return error;
        }

        if (OpeningBalance is { } amount && !InputLimits.IsValidAmount(amount))
        {
            yield return InputLimits.Error(nameof(OpeningBalance), AccountValidationMessages.OpeningBalanceInvalid);
        }
    }
}