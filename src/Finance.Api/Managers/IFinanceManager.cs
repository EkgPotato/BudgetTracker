using Finance.Api.Contracts.Finance;
using Finance.Api.Services;

namespace Finance.Api.Managers;

public interface IFinanceManager
{
    Task<IReadOnlyList<BudgetSpaceResponse>> GetSpacesAsync(string ownerId, CancellationToken cancellationToken);
    Task<bool> CanAccessSpaceAsync(string userId, Guid budgetSpaceId, CancellationToken cancellationToken);
    Task<BudgetSpaceResponse> CreateSpaceAsync(string ownerId, BudgetSpaceRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<TransferAccountResponse>> GetTransferAccountsAsync(string userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AccountResponse>> GetAccountsAsync(string ownerId, Guid? budgetSpaceId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AccountResponse>> GetAccountsAsync(string ownerId, CancellationToken cancellationToken)
        => GetAccountsAsync(ownerId, null, cancellationToken);
    Task<AccountResponse?> CreateAccountAsync(string ownerId, AccountRequest request, CancellationToken cancellationToken);
    Task<AccountResponse?> UpdateAccountAsync(string ownerId, Guid accountId, AccountRequest request, CancellationToken cancellationToken);
    Task<bool> ArchiveAccountAsync(string ownerId, Guid accountId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CategoryResponse>> GetCategoriesAsync(string ownerId, Guid? budgetSpaceId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CategoryResponse>> GetCategoriesAsync(string ownerId, CancellationToken cancellationToken)
        => GetCategoriesAsync(ownerId, null, cancellationToken);
    Task<CategoryResponse?> CreateCategoryAsync(string ownerId, CategoryRequest request, CancellationToken cancellationToken);
    Task<CategoryResponse?> UpdateCategoryAsync(string ownerId, Guid categoryId, CategoryRequest request, CancellationToken cancellationToken);
    Task<CategoryDeleteResult> DeleteCategoryAsync(string ownerId, Guid categoryId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TransactionResponse>> GetTransactionsAsync(string ownerId, Guid? budgetSpaceId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TransactionResponse>> GetTransactionsAsync(string ownerId, CancellationToken cancellationToken)
        => GetTransactionsAsync(ownerId, null, cancellationToken);
    Task<TransactionPageResponse> GetTransactionPageAsync(string ownerId, TransactionPageQuery query, CancellationToken cancellationToken);
    Task<TransactionResponse?> CreateTransactionAsync(string ownerId, TransactionRequest request, CancellationToken cancellationToken);
    Task<TransactionResponse?> UpdateTransactionAsync(string ownerId, Guid transactionId, TransactionRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteTransactionAsync(string ownerId, Guid transactionId, Guid version, CancellationToken cancellationToken);
    Task<TransferResponse?> CreateTransferAsync(string ownerId, TransferRequest request, CancellationToken cancellationToken);
    Task<DashboardResponse> DashboardAsync(string ownerId, Guid? budgetSpaceId, CancellationToken cancellationToken);
    Task<DashboardResponse> DashboardAsync(string ownerId, CancellationToken cancellationToken)
        => DashboardAsync(ownerId, null, cancellationToken);
    Task<MonthlyReportResponse> MonthlyReportAsync(string ownerId, int year, int month, Guid? budgetSpaceId, CancellationToken cancellationToken);
    Task<MonthlyReportResponse> MonthlyReportAsync(string ownerId, int year, int month, CancellationToken cancellationToken)
        => MonthlyReportAsync(ownerId, year, month, null, cancellationToken);
    Task<DateRangeReportResponse> ReportAsync(string ownerId, DateOnly from, DateOnly to, Guid? budgetSpaceId, CancellationToken cancellationToken);
    Task<DateRangeReportResponse> ReportAsync(string ownerId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        => ReportAsync(ownerId, from, to, null, cancellationToken);
}
