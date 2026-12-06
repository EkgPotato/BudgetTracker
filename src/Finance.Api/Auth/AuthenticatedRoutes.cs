namespace Finance.Api.Auth;

public static class AuthenticatedRoutes
{
    private const string Prefix = "api";

    public const string Accounts = Prefix + "/accounts";
    public const string BudgetSpaces = Prefix + "/budget-spaces";
    public const string CategoryLimits = BudgetSpaces + "/{walletId:guid}/category-limits";
    public const string RecurringBills = BudgetSpaces + "/{walletId:guid}/recurring-bills";
    public const string Categories = Prefix + "/categories";
    public const string Notifications = Prefix + "/notifications";
    public const string Transactions = Prefix + "/transactions";
    public const string Root = Prefix;
}