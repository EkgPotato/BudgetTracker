using Finance.Api.Features.Accounts.Contracts;
using Finance.Api.Features.Transactions;

namespace Finance.Api.Features.Reports;

public sealed record DashboardResponse(
    decimal TotalBalance,
    decimal IncomeThisMonth,
    decimal ExpenseThisMonth,
    IReadOnlyList<AccountResponse> Accounts,
    IReadOnlyList<TransactionResponse> RecentTransactions);