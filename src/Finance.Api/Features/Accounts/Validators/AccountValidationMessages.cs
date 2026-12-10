namespace Finance.Api.Features.Accounts.Validators;

/// <summary>Defines localization keys for account request validation.</summary>
internal static class AccountValidationMessages
{
    /// <summary>Identifies an invalid account description.</summary>
    public const string AccountDescriptionTooLong = nameof(AccountDescriptionTooLong);

    /// <summary>Identifies an invalid account name.</summary>
    public const string AccountNameRequired = nameof(AccountNameRequired);

    /// <summary>Identifies an unsupported account type.</summary>
    public const string AccountTypeInvalid = nameof(AccountTypeInvalid);

    /// <summary>Identifies an invalid opening balance.</summary>
    public const string OpeningBalanceInvalid = nameof(OpeningBalanceInvalid);
}