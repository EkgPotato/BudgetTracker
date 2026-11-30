using Finance.Api.Contracts.Finance;
using Finance.Api.Services;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Domain.Services;

namespace Finance.Api.Managers;

public sealed class FinanceManager(IFinanceDataService dataService) : IFinanceManager
{
    public async Task<IReadOnlyList<BudgetSpaceResponse>> GetSpacesAsync(string ownerId, CancellationToken token)
    {
        return (await dataService.GetSpacesAsync(ownerId, token))
            .Select(x => new BudgetSpaceResponse(x.Id, x.Name, x.IsActive,
                x.Members.Single(member => member.UserId == ownerId).Role, x.Members.Count > 1)).ToList();
    }

    public Task<bool> CanAccessSpaceAsync(string userId, Guid budgetSpaceId, CancellationToken token)
        => dataService.CanAccessSpaceAsync(userId, budgetSpaceId, token);

    public async Task<BudgetSpaceResponse> CreateSpaceAsync(string ownerId, BudgetSpaceRequest request,
        CancellationToken token)
    {
        var x = await dataService.CreateSpaceAsync(ownerId, request, token);
        return new BudgetSpaceResponse(x.Id, x.Name, x.IsActive, BudgetSpaceRole.Owner, false);
    }

    public Task<IReadOnlyList<TransferAccountResponse>> GetTransferAccountsAsync(string userId, CancellationToken token)
        => dataService.GetTransferAccountsAsync(userId, token);

    public async Task<IReadOnlyList<AccountResponse>> GetAccountsAsync(string ownerId, Guid? budgetSpaceId, CancellationToken token)
    {
        return await dataService.GetAccountBalancesAsync(ownerId, budgetSpaceId, token);
    }

    public Task<IReadOnlyList<AccountResponse>> GetAccountsAsync(string ownerId, CancellationToken token)
        => GetAccountsAsync(ownerId, null, token);

    public async Task<AccountResponse?> CreateAccountAsync(string ownerId, AccountRequest request,
        CancellationToken token)
    {
        var x = await dataService.CreateAccountAsync(ownerId, request, token);
        return x is null ? null : ToAccount(x);
    }

    public async Task<AccountResponse?> UpdateAccountAsync(string ownerId, Guid accountId, AccountRequest request,
        CancellationToken token)
    {
        var x = await dataService.UpdateAccountAsync(ownerId, accountId, request, token);
        return x is null ? null : ToAccount(x);
    }

    public Task<bool> ArchiveAccountAsync(string ownerId, Guid accountId, CancellationToken token)
        => dataService.ArchiveAccountAsync(ownerId, accountId, token);

    public async Task<IReadOnlyList<CategoryResponse>> GetCategoriesAsync(string ownerId, Guid? budgetSpaceId, CancellationToken token)
    {
        return (await dataService.GetCategoriesAsync(ownerId, budgetSpaceId, token)).Select(x =>
            new CategoryResponse(x.Id, x.BudgetSpaceId, x.ParentCategoryId, x.Name, x.AppliesTo, x.SortOrder,
                x.IsActive, x.Description)).ToList();
    }

    public Task<IReadOnlyList<CategoryResponse>> GetCategoriesAsync(string ownerId, CancellationToken token)
        => GetCategoriesAsync(ownerId, null, token);

    public async Task<CategoryResponse?> CreateCategoryAsync(string ownerId, CategoryRequest request,
        CancellationToken token)
    {
        var x = await dataService.CreateCategoryAsync(ownerId, request, token);
        return x is null
            ? null
            : new CategoryResponse(x.Id, x.BudgetSpaceId, x.ParentCategoryId, x.Name, x.AppliesTo, x.SortOrder,
                x.IsActive, x.Description);
    }

    public async Task<CategoryResponse?> UpdateCategoryAsync(string ownerId, Guid categoryId, CategoryRequest request,
        CancellationToken token)
    {
        var x = await dataService.UpdateCategoryAsync(ownerId, categoryId, request, token);
        return x is null ? null : ToCategory(x);
    }

    public Task<CategoryDeleteResult> DeleteCategoryAsync(string ownerId, Guid categoryId, CancellationToken token)
        => dataService.DeleteCategoryAsync(ownerId, categoryId, token);

    public Task<IReadOnlyList<TransactionResponse>> GetTransactionsAsync(string ownerId, Guid? budgetSpaceId, CancellationToken token)
        => dataService.GetTransactionResponsesAsync(ownerId, budgetSpaceId, null, token);

    public Task<IReadOnlyList<TransactionResponse>> GetTransactionsAsync(string ownerId, CancellationToken token)
        => GetTransactionsAsync(ownerId, null, token);

    public Task<TransactionPageResponse> GetTransactionPageAsync(string ownerId, TransactionPageQuery query, CancellationToken token)
        => dataService.GetTransactionPageAsync(ownerId, query, token);

    public async Task<TransactionResponse?> CreateTransactionAsync(string ownerId, TransactionRequest request,
        CancellationToken token)
    {
        var x = await dataService.CreateTransactionAsync(ownerId, request, token);
        return x is null
            ? null
            : TransactionResponse.FromTransaction(x);
    }

    public async Task<TransactionResponse?> UpdateTransactionAsync(string ownerId, Guid transactionId,
        TransactionRequest request, CancellationToken token)
    {
        var x = await dataService.UpdateTransactionAsync(ownerId, transactionId, request, token);
        return x is null ? null : TransactionResponse.FromTransaction(x);
    }

    public Task<bool> DeleteTransactionAsync(string ownerId, Guid transactionId, Guid version, CancellationToken token)
        => dataService.DeleteTransactionAsync(ownerId, transactionId, version, token);

    public async Task<TransferResponse?> CreateTransferAsync(string ownerId, TransferRequest request,
        CancellationToken token)
    {
        var x = await dataService.CreateTransferAsync(ownerId, request, token);
        return x is null
            ? null
            : new TransferResponse(x.Id, x.SourceAccountId, x.DestinationAccountId, x.Amount, x.OccurredOn,
                x.Description);
    }

    public async Task<DashboardResponse> DashboardAsync(string ownerId, Guid? budgetSpaceId, CancellationToken token)
    {
        var accounts = await GetAccountsAsync(ownerId, budgetSpaceId, token);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var startOfMonth = new DateOnly(today.Year, today.Month, 1);
        var endOfMonth = startOfMonth.AddMonths(1).AddDays(-1);
        var currentMonth = await dataService.GetReportCategoriesAsync(ownerId, startOfMonth, endOfMonth, budgetSpaceId, token);
        var recentTransactions = await dataService.GetTransactionResponsesAsync(ownerId, budgetSpaceId, 8, token);
        return new DashboardResponse(
            accounts.Sum(account => account.Balance),
            currentMonth.Where(item => item.Kind == TransactionKind.Income).Sum(item => item.Total),
            currentMonth.Where(item => item.Kind == TransactionKind.Expense).Sum(item => item.Total),
            accounts,
            recentTransactions);
    }

    public Task<DashboardResponse> DashboardAsync(string ownerId, CancellationToken token)
        => DashboardAsync(ownerId, null, token);

    public async Task<MonthlyReportResponse> MonthlyReportAsync(string ownerId, int year, int month, Guid? budgetSpaceId, CancellationToken token)
    {
        var from = new DateOnly(year, month, 1);
        var to = from.AddMonths(1).AddDays(-1);
        var report = await BuildReportAsync(ownerId, from, to, budgetSpaceId, token);
        return new MonthlyReportResponse(year, month, report.Income, report.Expenses, report.Categories);
    }

    public Task<MonthlyReportResponse> MonthlyReportAsync(string ownerId, int year, int month, CancellationToken token)
        => MonthlyReportAsync(ownerId, year, month, null, token);

    public async Task<DateRangeReportResponse> ReportAsync(string ownerId, DateOnly from, DateOnly to, Guid? budgetSpaceId, CancellationToken token)
    {
        var report = await BuildReportAsync(ownerId, from, to, budgetSpaceId, token);
        return new DateRangeReportResponse(from, to, report.Income, report.Expenses, report.Categories);
    }

    public Task<DateRangeReportResponse> ReportAsync(string ownerId, DateOnly from, DateOnly to, CancellationToken token)
        => ReportAsync(ownerId, from, to, null, token);

    private static AccountResponse ToAccount(Account x)
    {
        return new AccountResponse(x.Id, x.Name, x.Type, x.Currency, x.IsActive, x.BudgetSpaceId,
            x.BudgetSpace?.Name ?? string.Empty,
            BalanceCalculator.Sum(x.Transactions), x.Description);
    }

    private static CategoryResponse ToCategory(Category x) => new(x.Id, x.BudgetSpaceId, x.ParentCategoryId, x.Name,
        x.AppliesTo, x.SortOrder, x.IsActive, x.Description);

    private async Task<ReportSummary> BuildReportAsync(
        string ownerId,
        DateOnly from,
        DateOnly to,
        Guid? budgetSpaceId,
        CancellationToken token)
    {
        var categories = await dataService.GetReportCategoriesAsync(ownerId, from, to, budgetSpaceId, token);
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
