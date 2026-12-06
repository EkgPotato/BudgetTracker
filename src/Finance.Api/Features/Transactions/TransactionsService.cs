using Finance.Api.Features.BudgetSpaces;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Finance.Api.Errors;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Api.Features.Transfers;
using System.Linq.Expressions;

namespace Finance.Api.Features.Transactions;

public sealed class TransactionsService(FinanceDbContext database)
{
    public Task<TransferCopyResponse?> GetTransferCopyAsync(string userId, Guid transactionId, CancellationToken token)
    {
        var accounts = database.WritableAccounts(userId).Select(account => account.Id);
        return database.Transactions.AsNoTracking().Where(item => item.Id == transactionId &&
            item.Transfer != null && accounts.Contains(item.Transfer.SourceAccountId) &&
            accounts.Contains(item.Transfer.DestinationAccountId))
            .Select(item => new TransferCopyResponse(item.Transfer!.SourceAccountId, item.Transfer.DestinationAccountId,
                item.Transfer.Amount, item.Transfer.Description, item.Transfer.IsNoteShared))
            .SingleOrDefaultAsync(token);
    }

    public async Task<IReadOnlyList<TransactionResponse>> GetTransactionResponsesAsync(
        string userId, Guid? budgetSpaceId, int? limit, CancellationToken token)
    {
        IQueryable<FinancialTransaction> query = OrderTransactions(database.ReadableTransactions(userId, budgetSpaceId));
        if (limit is int take) query = query.Take(take);
        return await ProjectTransactions(query, userId).ToListAsync(token);
    }

    public async Task<TransactionPageResponse> GetTransactionPageAsync(string ownerId, TransactionPageQuery filter, CancellationToken token)
    {
        var query = database.ReadableTransactions(ownerId, filter.BudgetSpaceId);
        if (filter.From is not null) query = query.Where(item => item.OccurredOn >= filter.From.Value);
        if (filter.To is not null) query = query.Where(item => item.OccurredOn <= filter.To.Value);
        if (filter.Kinds.Length > 0) query = query.Where(item => filter.Kinds.Contains(item.Kind));
        if (filter.AccountIds.Length > 0) query = query.Where(item => filter.AccountIds.Contains(item.AccountId));
        if (filter.CategoryIds.Length > 0) query = query.Where(item => item.CategoryId.HasValue && filter.CategoryIds.Contains(item.CategoryId.Value));

        var total = await query.CountAsync(token);
        var items = await ProjectTransactions(OrderTransactionPage(query, filter).Skip(filter.Offset).Take(filter.Limit), ownerId)
            .ToListAsync(token);
        return new TransactionPageResponse(items, total, filter.Offset, filter.Limit);
    }

    public Task<FinancialTransaction?> CreateTransactionAsync(string ownerId, TransactionRequest request,
        CancellationToken token)
        => database.RunCategoryMutationAsync<FinancialTransaction?>(async () =>
    {
        var account = await database.WritableAccounts(ownerId).SingleOrDefaultAsync(item => item.Id == request.AccountId, token);
        if (account is null) return null;
        var category = await FindTransactionCategoryAsync(request, account.BudgetSpaceId, token);
        if (category is null) return null;
        var item = new FinancialTransaction
        {
            Account = account, Category = category, Kind = request.Kind, Amount = request.Amount,
            OccurredOn = request.OccurredOn, Description = request.Description?.Trim()
        };
        database.Transactions.Add(item);
        await database.SaveChangesAsync(token);
        return item;
    }, token);

    public Task<FinancialTransaction?> UpdateTransactionAsync(string ownerId, Guid transactionId,
        TransactionRequest request, CancellationToken token)
        => database.RunCategoryMutationAsync<FinancialTransaction?>(async () =>
    {
        var item = await FindWritableTransactionAsync(ownerId, transactionId, token);
        if (item is null) return null;
        if (item.Version != request.Version) throw new ApiProblemException(StatusCodes.Status409Conflict, "TransactionVersionConflict");
        if (request.Kind != TransactionKind.Expense && await database.RecurringBillOccurrences.AnyAsync(
                occurrence => occurrence.TransactionId == transactionId, token))
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "RecurringBillExpenseRequired");
        var spaceId = item.Account!.BudgetSpaceId;
        var account = await database.WritableAccounts(ownerId).SingleOrDefaultAsync(row =>
            row.Id == request.AccountId && row.BudgetSpaceId == spaceId, token);
        if (account is null) return null;
        var category = await FindTransactionCategoryAsync(request, spaceId, token);
        if (category is null) return null;
        item.AccountId = account.Id;
        item.CategoryId = category.Id;
        item.Kind = request.Kind;
        item.Amount = request.Amount;
        item.OccurredOn = request.OccurredOn;
        item.Description = request.Description?.Trim();
        item.Version = Guid.NewGuid();
        item.Account = account;
        item.Category = category;
        await SaveTransactionMutationAsync(token);
        return item;
    }, token);

    public Task<bool> DeleteTransactionAsync(string ownerId, Guid transactionId, Guid version, CancellationToken token)
        => database.RunCategoryMutationAsync(async () =>
    {
        var item = await FindWritableTransactionAsync(ownerId, transactionId, token);
        if (item is null) return false;
        if (item.Version != version) throw new ApiProblemException(StatusCodes.Status409Conflict, "TransactionVersionConflict");
        var occurrence = await database.RecurringBillOccurrences.SingleOrDefaultAsync(
            occurrence => occurrence.TransactionId == transactionId, token);
        if (occurrence is not null)
        {
            occurrence.TransactionId = null;
            occurrence.Status = BillOccurrenceStatus.Pending;
            occurrence.DecisionVersion = null;
            occurrence.Version = Guid.NewGuid();
        }
        database.Transactions.Remove(item);
        await SaveTransactionMutationAsync(token);
        return true;
    }, token);

    private static IOrderedQueryable<FinancialTransaction> OrderTransactions(IQueryable<FinancialTransaction> query)
        => query.OrderByDescending(item => item.OccurredOn).ThenByDescending(item => item.CreatedAtUtc).ThenByDescending(item => item.Id);

    private static IOrderedQueryable<FinancialTransaction> OrderTransactionPage(
        IQueryable<FinancialTransaction> query, TransactionPageQuery filter)
    {
        var descending = filter.SortDirection == TransactionSortDirection.Descending;
        var ordered = filter.SortBy switch
        {
            TransactionSortColumn.Kind => OrderBy(item => item.Kind),
            TransactionSortColumn.Category => OrderBy(item => item.Category == null ? null :
                item.Category.ParentCategory == null ? item.Category.Name : item.Category.ParentCategory.Name),
            TransactionSortColumn.Subcategory => OrderBy(item => item.Category == null ||
                item.Category.ParentCategory == null ? null : item.Category.Name),
            TransactionSortColumn.Account => OrderBy(item => item.Account!.Name),
            TransactionSortColumn.Date => OrderBy(item => item.OccurredOn),
            TransactionSortColumn.Amount => OrderBy(item =>
                item.Kind == TransactionKind.Expense || item.Kind == TransactionKind.TransferDebit ? -item.Amount : item.Amount),
            _ => null
        };
        return ordered is null ? OrderTransactions(query) : ordered.ThenByDescending(item => item.OccurredOn)
            .ThenByDescending(item => item.CreatedAtUtc).ThenByDescending(item => item.Id);

        IOrderedQueryable<FinancialTransaction> OrderBy<TKey>(Expression<Func<FinancialTransaction, TKey>> key) =>
            descending ? query.OrderByDescending(key) : query.OrderBy(key);
    }

    private IQueryable<TransactionResponse> ProjectTransactions(IQueryable<FinancialTransaction> query, string userId)
    {
        var accessibleSpaces = database.AccessibleSpaces(userId);
        var writableAccounts = database.WritableAccounts(userId).Select(account => account.Id);
        return query.Select(item => new TransactionResponse(
            item.Id, item.Kind, item.Amount, item.OccurredOn,
            item.Transfer == null || item.Transfer.IsNoteShared ||
                (accessibleSpaces.Contains(item.Transfer.SourceAccount!.BudgetSpaceId) &&
                 accessibleSpaces.Contains(item.Transfer.DestinationAccount!.BudgetSpaceId)) ? item.Description : null,
            item.AccountId, item.Account!.Name, item.CategoryId, item.Category == null ? null : item.Category.Name,
            item.Category == null || item.Category.ParentCategory == null ? null : item.Category.ParentCategory.Name,
            item.Version, item.Transfer != null && writableAccounts.Contains(item.Transfer.SourceAccountId) &&
                writableAccounts.Contains(item.Transfer.DestinationAccountId)));
    }

    private Task<FinancialTransaction?> FindWritableTransactionAsync(string userId, Guid transactionId, CancellationToken token)
    {
        var spaces = database.AccessibleSpaces(userId);
        return database.Transactions.Include(item => item.Account).SingleOrDefaultAsync(item =>
            item.Id == transactionId && spaces.Contains(item.Account!.BudgetSpaceId) &&
            (item.Kind == TransactionKind.Income || item.Kind == TransactionKind.Expense) && item.TransferId == null, token);
    }

    private Task<Category?> FindTransactionCategoryAsync(TransactionRequest request, Guid spaceId, CancellationToken token)
        => database.Categories.Include(item => item.ParentCategory).SingleOrDefaultAsync(item =>
            item.Id == request.CategoryId && item.BudgetSpaceId == spaceId && item.IsActive && item.AppliesTo == request.Kind, token);

    private async Task SaveTransactionMutationAsync(CancellationToken token)
    {
        try { await database.SaveChangesAsync(token); }
        catch (DbUpdateConcurrencyException exception) { throw new ApiProblemException(StatusCodes.Status409Conflict, "TransactionVersionConflict", exception); }
    }
}
