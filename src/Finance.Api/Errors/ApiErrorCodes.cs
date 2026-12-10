namespace Finance.Api.Errors;

/// <summary>Defines error codes returned by the API.</summary>
public static class ApiErrorCodes
{
    /// <summary>Indicates that an account name is already in use.</summary>
    public const string AccountNameAlreadyExists = nameof(AccountNameAlreadyExists);

    /// <summary>Indicates that an account is unavailable to the user.</summary>
    public const string AccountNotFound = nameof(AccountNotFound);

    /// <summary>Indicates that a budget space is unavailable to the user.</summary>
    public const string BudgetSharingNotFound = nameof(BudgetSharingNotFound);

    /// <summary>Indicates that the authenticated identity has no user identifier.</summary>
    public const string MissingUserIdentifier = nameof(MissingUserIdentifier);
}