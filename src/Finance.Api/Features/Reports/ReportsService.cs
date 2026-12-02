using Finance.Api.Features.BudgetSpaces;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Finance.Api.Features.Accounts;
using Finance.Api.Features.Transactions;
using Finance.Domain.Enums;

namespace Finance.Api.Features.Reports;

public sealed class ReportsService(FinanceDbContext database, AccountsService accountsService, TransactionsService transactionsService)
{
    public async Task<DashboardResponse> DashboardAsync(string ownerId, Guid? budgetSpaceId, CancellationToken token)
    {
        var accounts = await accountsService.GetAccountBalancesAsync(ownerId, budgetSpaceId, token);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var startOfMonth = new DateOnly(today.Year, today.Month, 1);
        var endOfMonth = startOfMonth.AddMonths(1).AddDays(-1);
        var currentMonth = await BuildReportAsync(ownerId, startOfMonth, endOfMonth, budgetSpaceId, token);
        var recentTransactions = await transactionsService.GetTransactionResponsesAsync(ownerId, budgetSpaceId, 8, token);
        return new DashboardResponse(
            accounts.Sum(account => account.Balance),
            currentMonth.Income,
            currentMonth.Expenses,
            accounts,
            recentTransactions);
    }

    public async Task<MonthlyReportResponse> MonthlyReportAsync(string ownerId, int year, int month, Guid? budgetSpaceId, CancellationToken token)
    {
        var from = new DateOnly(year, month, 1);
        var to = from.AddMonths(1).AddDays(-1);
        var report = await BuildReportAsync(ownerId, from, to, budgetSpaceId, token);
        return new MonthlyReportResponse(year, month, report.Income, report.Expenses, report.Categories);
    }

    public async Task<DateRangeReportResponse> ReportAsync(string ownerId, DateOnly from, DateOnly to, Guid? budgetSpaceId, CancellationToken token)
    {
        var report = await BuildReportAsync(ownerId, from, to, budgetSpaceId, token);
        return new DateRangeReportResponse(from, to, report.Income, report.Expenses, report.Categories);
    }

    public async Task<IReadOnlyList<ReportCategoryResponse>> GetReportCategoriesAsync(string ownerId, DateOnly from, DateOnly to, Guid? budgetSpaceId, CancellationToken token)
    {
        return await database.ReadableTransactions(ownerId, budgetSpaceId)
            .Where(item => item.OccurredOn >= from && item.OccurredOn <= to &&
                (item.Kind == TransactionKind.Income || item.Kind == TransactionKind.Expense))
            .GroupBy(item => new { item.Kind, item.CategoryId, Category = item.Category == null ? null : item.Category.Name })
            .Select(group => new ReportCategoryResponse(group.Key.Kind, group.Key.CategoryId, group.Key.Category,
                group.Sum(item => item.Amount), group.Count()))
            .ToListAsync(token);
    }

    private async Task<ReportSummary> BuildReportAsync(
        string ownerId,
        DateOnly from,
        DateOnly to,
        Guid? budgetSpaceId,
        CancellationToken token)
    {
        var categories = await GetReportCategoriesAsync(ownerId, from, to, budgetSpaceId, token);
        return new ReportSummary(
            categories.Where(item => item.Kind == TransactionKind.Income).Sum(item => item.Total),
            categories.Where(item => item.Kind == TransactionKind.Expense).Sum(item => item.Total),
            categories);
    }

    private sealed record ReportSummary(
        decimal Income,
        decimal Expenses,
        IReadOnlyList<ReportCategoryResponse> Categories);
}
