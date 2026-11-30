using Finance.Api.Contracts.Finance;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Domain.Services;

namespace Finance.Api.Services;

public interface IFinanceDataService
{
    Task<List<BudgetSpace>> GetSpacesAsync(string ownerId, CancellationToken cancellationToken);
    async Task<bool> CanAccessSpaceAsync(string userId, Guid budgetSpaceId, CancellationToken cancellationToken)
        => (await GetSpacesAsync(userId, cancellationToken)).Any(space => space.Id == budgetSpaceId && space.IsActive);
    Task<BudgetSpace> CreateSpaceAsync(string ownerId, BudgetSpaceRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<TransferAccountResponse>> GetTransferAccountsAsync(string userId, CancellationToken cancellationToken)
        => throw new NotSupportedException();
    Task<List<Account>> GetAccountsAsync(string ownerId, CancellationToken cancellationToken);
    Task<List<Account>> GetAccountsAsync(string ownerId, Guid? budgetSpaceId, CancellationToken cancellationToken)
        => GetAccountsAsync(ownerId, cancellationToken);
    async Task<IReadOnlyList<AccountResponse>> GetAccountBalancesAsync(string ownerId, Guid? budgetSpaceId, CancellationToken cancellationToken)
    {
        var accounts = await GetAccountsAsync(ownerId, budgetSpaceId, cancellationToken);
        return accounts.Select(account => new AccountResponse(account.Id, account.Name, account.Type, account.Currency,
            account.IsActive, account.BudgetSpaceId, account.BudgetSpace?.Name ?? string.Empty,
            BalanceCalculator.Sum(account.Transactions), account.Description)).ToList();
    }
    Task<Account?> CreateAccountAsync(string ownerId, AccountRequest request, CancellationToken cancellationToken);
    Task<Account?> UpdateAccountAsync(string ownerId, Guid accountId, AccountRequest request, CancellationToken cancellationToken)
        => throw new NotSupportedException();
    Task<bool> ArchiveAccountAsync(string ownerId, Guid accountId, CancellationToken cancellationToken)
        => throw new NotSupportedException();
    Task<List<Category>> GetCategoriesAsync(string ownerId, CancellationToken cancellationToken);
    Task<List<Category>> GetCategoriesAsync(string ownerId, Guid? budgetSpaceId, CancellationToken cancellationToken)
        => GetCategoriesAsync(ownerId, cancellationToken);
    Task<Category?> CreateCategoryAsync(string ownerId, CategoryRequest request, CancellationToken cancellationToken);
    Task<Category?> UpdateCategoryAsync(string ownerId, Guid categoryId, CategoryRequest request, CancellationToken cancellationToken)
        => throw new NotSupportedException();
    Task<CategoryDeleteResult> DeleteCategoryAsync(string ownerId, Guid categoryId, CancellationToken cancellationToken)
        => throw new NotSupportedException();
    Task<List<FinancialTransaction>> GetTransactionsAsync(string ownerId, CancellationToken cancellationToken);
    Task<List<FinancialTransaction>> GetTransactionsAsync(string ownerId, Guid? budgetSpaceId, CancellationToken cancellationToken)
        => GetTransactionsAsync(ownerId, cancellationToken);
    async Task<IReadOnlyList<TransactionResponse>> GetTransactionResponsesAsync(
        string userId, Guid? budgetSpaceId, int? limit, CancellationToken cancellationToken)
        => (await GetTransactionsAsync(userId, null, null, limit, budgetSpaceId, cancellationToken))
            .Select(TransactionResponse.FromTransaction).ToList();
    Task<TransactionPageResponse> GetTransactionPageAsync(string ownerId, TransactionPageQuery query, CancellationToken cancellationToken)
        => throw new NotSupportedException();
    async Task<IReadOnlyList<ReportCategoryResponse>> GetReportCategoriesAsync(string ownerId, DateOnly from, DateOnly to, Guid? budgetSpaceId, CancellationToken cancellationToken)
    {
        var rows = await GetTransactionsAsync(ownerId, from, to, null, budgetSpaceId, cancellationToken);
        return rows.Where(item => item.Kind is TransactionKind.Income or TransactionKind.Expense)
            .GroupBy(item => new { item.Kind, item.CategoryId, Category = item.Category?.Name })
            .Select(group => new ReportCategoryResponse(group.Key.Kind, group.Key.CategoryId, group.Key.Category,
                group.Sum(item => item.Amount), group.Count())).ToList();
    }
    Task<IReadOnlyList<ReportCategoryResponse>> GetReportCategoriesAsync(string ownerId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        => GetReportCategoriesAsync(ownerId, from, to, null, cancellationToken);
    async Task<List<FinancialTransaction>> GetTransactionsAsync(
        string ownerId,
        DateOnly? from,
        DateOnly? to,
        int? take,
        Guid? budgetSpaceId,
        CancellationToken cancellationToken)
    {
        var transactions = await GetTransactionsAsync(ownerId, budgetSpaceId, cancellationToken);
        var query = transactions.AsEnumerable();
        if (from is not null) query = query.Where(item => item.OccurredOn >= from.Value);
        if (to is not null) query = query.Where(item => item.OccurredOn <= to.Value);
        if (take is not null) query = query.Take(take.Value);
        return query.ToList();
    }
    Task<List<FinancialTransaction>> GetTransactionsAsync(
        string ownerId,
        DateOnly? from,
        DateOnly? to,
        int? take,
        CancellationToken cancellationToken)
        => GetTransactionsAsync(ownerId, from, to, take, null, cancellationToken);
    Task<FinancialTransaction?> CreateTransactionAsync(string ownerId, TransactionRequest request, CancellationToken cancellationToken);
    Task<FinancialTransaction?> UpdateTransactionAsync(string ownerId, Guid transactionId, TransactionRequest request, CancellationToken cancellationToken)
        => throw new NotSupportedException();
    Task<bool> DeleteTransactionAsync(string ownerId, Guid transactionId, Guid version, CancellationToken cancellationToken)
        => throw new NotSupportedException();
    Task<Transfer?> CreateTransferAsync(string ownerId, TransferRequest request, CancellationToken cancellationToken);
}
