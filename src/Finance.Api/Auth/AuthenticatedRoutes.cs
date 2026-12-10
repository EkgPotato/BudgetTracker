namespace Finance.Api.Auth;

/// <summary>Defines route prefixes for authenticated API controllers.</summary>
public static class AuthenticatedRoutes
{
    /// <summary>Defines the common API prefix.</summary>
    private const string Prefix = "api";

    /// <summary>Defines the accounts route.</summary>
    public const string Accounts = Prefix + "/accounts";

    /// <summary>Identifies an account by its GUID.</summary>
    public const string AccountId = "{accountId:guid}";

    /// <summary>Defines the budget spaces route.</summary>
    public const string BudgetSpaces = Prefix + "/budget-spaces";

    /// <summary>Defines the categories route.</summary>
    public const string Categories = Prefix + "/categories";

    /// <summary>Defines the category limits route for a budget space.</summary>
    public const string CategoryLimits = BudgetSpaces + "/{walletId:guid}/category-limits";

    /// <summary>Defines the notifications route.</summary>
    public const string Notifications = Prefix + "/notifications";

    /// <summary>Defines the recurring bills route for a budget space.</summary>
    public const string RecurringBills = BudgetSpaces + "/{walletId:guid}/recurring-bills";

    /// <summary>Defines the common API root route.</summary>
    public const string Root = Prefix;

    /// <summary>Defines the transactions route.</summary>
    public const string Transactions = Prefix + "/transactions";
}