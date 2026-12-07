using System.ComponentModel.DataAnnotations;
using Finance.Api.Validators;
using Finance.Domain.Enums;

namespace Finance.Api.Features.Accounts;

/// <summary>Validates account fields shared by creation and update requests.</summary>
internal static class AccountRequestValidation
{
    /// <summary>Returns field-specific errors for invalid shared account values.</summary>
    public static IEnumerable<ValidationResult> Validate(string? name, AccountType type, string? description)
    {
        if (description?.Length > InputLimits.DescriptionLength)
        {
            yield return InputLimits.Error(nameof(CreateAccountRequest.Description), AccountValidationMessages.AccountDescriptionTooLong);
        }

        if (!InputLimits.IsValidName(name))
        {
            yield return InputLimits.Error(nameof(CreateAccountRequest.Name), AccountValidationMessages.AccountNameRequired);
        }

        if (type is not (AccountType.Bank or AccountType.Savings))
        {
            yield return InputLimits.Error(nameof(CreateAccountRequest.Type), AccountValidationMessages.AccountTypeInvalid);
        }
    }
}