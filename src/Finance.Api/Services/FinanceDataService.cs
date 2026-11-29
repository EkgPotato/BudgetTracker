using Finance.Api.Contracts.Finance;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Infrastructure.Data;
using Finance.Localization;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Services;

public sealed class FinanceDataService(FinanceDbContext database) : IFinanceDataService
{
    public Task<List<BudgetSpace>> GetSpacesAsync(string ownerId, CancellationToken token)
    {
        return database.BudgetSpaces.AsNoTracking().Where(space => space.OwnerId == ownerId)
            .OrderBy(space => space.Name).ToListAsync(token);
    }

    public async Task<BudgetSpace> CreateSpaceAsync(string ownerId, BudgetSpaceRequest request, CancellationToken token)
    {
        var name = request.Name!.Trim();
        if (await database.BudgetSpaces.AnyAsync(space => space.OwnerId == ownerId && space.Name == name, token))
            throw new InvalidOperationException(ValidationMessages.Get("BudgetSpaceNameAlreadyExists"));

        var space = new BudgetSpace { OwnerId = ownerId, Name = name };
        database.BudgetSpaces.Add(space);
        await database.SaveChangesAsync(token);
        return space;
    }

    public Task<List<Account>> GetAccountsAsync(string ownerId, Guid? budgetSpaceId, CancellationToken token)
    {
        return database.Accounts.AsNoTracking().Include(account => account.BudgetSpace)
            .Include(account => account.Transactions).Where(account => account.BudgetSpace!.OwnerId == ownerId &&
                (!budgetSpaceId.HasValue || account.BudgetSpaceId == budgetSpaceId.Value))
            .OrderBy(account => account.Name).ToListAsync(token);
    }

    public Task<List<Account>> GetAccountsAsync(string ownerId, CancellationToken token)
        => GetAccountsAsync(ownerId, null, token);

    public async Task<IReadOnlyList<AccountResponse>> GetAccountBalancesAsync(string ownerId, Guid? budgetSpaceId, CancellationToken token)
    {
        return await database.Accounts.AsNoTracking()
            .Where(account => account.BudgetSpace!.OwnerId == ownerId && account.IsActive &&
                (!budgetSpaceId.HasValue || account.BudgetSpaceId == budgetSpaceId.Value))
            .OrderBy(account => account.Name)
            .Select(account => new AccountResponse(
                account.Id, account.Name, account.Type, account.Currency, account.IsActive, account.BudgetSpaceId,
                account.BudgetSpace!.Name,
                account.Transactions.Sum(item => (decimal?)(
                    item.Kind == TransactionKind.Expense || item.Kind == TransactionKind.TransferDebit
                        ? -item.Amount : item.Amount)) ?? 0m, account.Description))
            .ToListAsync(token);
    }

    public async Task<Account?> CreateAccountAsync(string ownerId, AccountRequest request, CancellationToken token)
    {
        var space = await database.BudgetSpaces.SingleOrDefaultAsync(
            item => item.Id == request.BudgetSpaceId && item.OwnerId == ownerId, token);
        if (space is null) return null;
        var account = new Account { BudgetSpaceId = space.Id, Name = request.Name!.Trim(), Type = request.Type,
            Description = request.Description?.Trim() };
        database.Accounts.Add(account);
        if (request.OpeningBalance > 0)
            database.Transactions.Add(new FinancialTransaction
            {
                Account = account, Amount = request.OpeningBalance.Value, Kind = TransactionKind.OpeningBalance,
                OccurredOn = request.OpeningBalanceDate ?? DateOnly.FromDateTime(DateTime.Today),
                Description = "Opening balance"
            });
        await database.SaveChangesAsync(token);
        return account;
    }

    public async Task<Account?> UpdateAccountAsync(string ownerId, Guid accountId, AccountRequest request, CancellationToken token)
    {
        var account = await database.Accounts.Include(item => item.BudgetSpace).Include(item => item.Transactions)
            .SingleOrDefaultAsync(item => item.Id == accountId && item.BudgetSpace!.OwnerId == ownerId && item.IsActive, token);
        if (account is null || account.BudgetSpaceId != request.BudgetSpaceId) return null;
        account.Name = request.Name!.Trim();
        account.Type = request.Type;
        account.Description = request.Description?.Trim();
        await database.SaveChangesAsync(token);
        return account;
    }

    public async Task<bool> ArchiveAccountAsync(string ownerId, Guid accountId, CancellationToken token)
    {
        var account = await database.Accounts.Include(item => item.BudgetSpace)
            .SingleOrDefaultAsync(item => item.Id == accountId && item.BudgetSpace!.OwnerId == ownerId && item.IsActive, token);
        if (account is null) return false;
        account.IsActive = false;
        await database.SaveChangesAsync(token);
        return true;
    }

    public Task<List<Category>> GetCategoriesAsync(string ownerId, Guid? budgetSpaceId, CancellationToken token)
    {
        return database.Categories.AsNoTracking().Include(category => category.BudgetSpace)
            .Where(category => category.BudgetSpace!.OwnerId == ownerId &&
                (!budgetSpaceId.HasValue || category.BudgetSpaceId == budgetSpaceId.Value)).OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Name).ToListAsync(token);
    }

    public Task<List<Category>> GetCategoriesAsync(string ownerId, CancellationToken token)
        => GetCategoriesAsync(ownerId, null, token);

    public async Task<Category?> CreateCategoryAsync(string ownerId, CategoryRequest request, CancellationToken token)
    {
        var validSpace =
            await database.BudgetSpaces.AnyAsync(space => space.Id == request.BudgetSpaceId && space.OwnerId == ownerId,
                token);
        if (!validSpace) return null;
        if (request.ParentCategoryId is not null)
        {
            var parent = await database.Categories.SingleOrDefaultAsync(category =>
                category.Id == request.ParentCategoryId &&
                category.BudgetSpaceId == request.BudgetSpaceId &&
                category.AppliesTo == request.AppliesTo,
                token);
            if (parent is null) return null;
        }
        var category = new Category
        {
            BudgetSpaceId = request.BudgetSpaceId, Name = request.Name!.Trim(), AppliesTo = request.AppliesTo,
            ParentCategoryId = request.ParentCategoryId, SortOrder = request.SortOrder,
            Description = request.Description?.Trim()
        };
        database.Categories.Add(category);
        await database.SaveChangesAsync(token);
        return category;
    }

    public async Task<Category?> UpdateCategoryAsync(string ownerId, Guid categoryId, CategoryRequest request, CancellationToken token)
    {
        var category = await database.Categories.Include(item => item.BudgetSpace)
            .SingleOrDefaultAsync(item => item.Id == categoryId && item.BudgetSpace!.OwnerId == ownerId, token);
        if (category is null || category.BudgetSpaceId != request.BudgetSpaceId || categoryId == request.ParentCategoryId) return null;
        if (request.ParentCategoryId is not null)
        {
            var parent = await database.Categories.SingleOrDefaultAsync(item => item.Id == request.ParentCategoryId &&
                item.BudgetSpaceId == category.BudgetSpaceId && item.AppliesTo == request.AppliesTo, token);
            if (parent is null) return null;

            // A category cannot be moved below one of its own descendants.
            var ancestor = parent;
            while (ancestor.ParentCategoryId is not null)
            {
                if (ancestor.ParentCategoryId == category.Id) return null;
                ancestor = await database.Categories.SingleOrDefaultAsync(item => item.Id == ancestor.ParentCategoryId, token)
                    ?? throw new InvalidOperationException("Category hierarchy is invalid.");
            }
        }
        category.Name = request.Name!.Trim();
        category.AppliesTo = request.AppliesTo;
        category.ParentCategoryId = request.ParentCategoryId;
        category.SortOrder = request.SortOrder;
        category.Description = request.Description?.Trim();
        await database.SaveChangesAsync(token);
        return category;
    }

    public async Task<bool> DeleteCategoryAsync(string ownerId, Guid categoryId, CancellationToken token)
    {
        var category = await database.Categories.Include(item => item.BudgetSpace)
            .SingleOrDefaultAsync(item => item.Id == categoryId && item.BudgetSpace!.OwnerId == ownerId, token);
        if (category is null) return false;
        var all = await database.Categories.Where(item => item.BudgetSpaceId == category.BudgetSpaceId).ToListAsync(token);
        var ids = new HashSet<Guid> { category.Id };
        while (all.Where(item => item.ParentCategoryId is not null && ids.Contains(item.ParentCategoryId.Value))
                   .Select(item => item.Id).Where(ids.Add).Any()) { }
        if (await database.Transactions.AnyAsync(item => item.CategoryId.HasValue && ids.Contains(item.CategoryId.Value), token)) return false;
        database.Categories.RemoveRange(all.Where(item => ids.Contains(item.Id)));
        await database.SaveChangesAsync(token);
        return true;
    }

    public Task<List<FinancialTransaction>> GetTransactionsAsync(string ownerId, Guid? budgetSpaceId, CancellationToken token)
    {
        return TransactionQuery(ownerId, budgetSpaceId)
            .OrderByDescending(item => item.OccurredOn).ThenByDescending(item => item.CreatedAtUtc)
            .ThenByDescending(item => item.Id).ToListAsync(token);
    }

    public Task<List<FinancialTransaction>> GetTransactionsAsync(string ownerId, CancellationToken token)
        => GetTransactionsAsync(ownerId, null, token);

    public async Task<TransactionPageResponse> GetTransactionPageAsync(string ownerId, TransactionPageQuery filter, CancellationToken token)
    {
        var query = TransactionQuery(ownerId, filter.BudgetSpaceId);
        if (filter.From is not null) query = query.Where(item => item.OccurredOn >= filter.From.Value);
        if (filter.To is not null) query = query.Where(item => item.OccurredOn <= filter.To.Value);
        if (filter.Kinds.Length > 0) query = query.Where(item => filter.Kinds.Contains(item.Kind));
        if (filter.AccountIds.Length > 0) query = query.Where(item => filter.AccountIds.Contains(item.AccountId));
        if (filter.CategoryIds.Length > 0) query = query.Where(item => item.CategoryId.HasValue && filter.CategoryIds.Contains(item.CategoryId.Value));

        var total = await query.CountAsync(token);
        var items = await query.OrderByDescending(item => item.OccurredOn).ThenByDescending(item => item.CreatedAtUtc)
            .ThenByDescending(item => item.Id).Skip(filter.Offset).Take(filter.Limit)
            .Select(item => new TransactionResponse(item.Id, item.Kind, item.Amount, item.OccurredOn, item.Description,
                item.AccountId, item.Account!.Name, item.CategoryId, item.Category == null ? null : item.Category.Name,
                item.Category == null || item.Category.ParentCategory == null ? null : item.Category.ParentCategory.Name))
            .ToListAsync(token);
        return new TransactionPageResponse(items, total, filter.Offset, filter.Limit);
    }

    public async Task<IReadOnlyList<ReportCategoryResponse>> GetReportCategoriesAsync(string ownerId, DateOnly from, DateOnly to, Guid? budgetSpaceId, CancellationToken token)
    {
        return await TransactionQuery(ownerId, budgetSpaceId)
            .Where(item => item.OccurredOn >= from && item.OccurredOn <= to &&
                (item.Kind == TransactionKind.Income || item.Kind == TransactionKind.Expense))
            .GroupBy(item => new { item.Kind, item.CategoryId, Category = item.Category == null ? null : item.Category.Name })
            .Select(group => new ReportCategoryResponse(group.Key.Kind, group.Key.CategoryId, group.Key.Category,
                group.Sum(item => item.Amount), group.Count()))
            .ToListAsync(token);
    }

    public Task<IReadOnlyList<ReportCategoryResponse>> GetReportCategoriesAsync(string ownerId, DateOnly from, DateOnly to, CancellationToken token)
        => GetReportCategoriesAsync(ownerId, from, to, null, token);

    public Task<List<FinancialTransaction>> GetTransactionsAsync(
        string ownerId,
        DateOnly? from,
        DateOnly? to,
        int? take,
        Guid? budgetSpaceId,
        CancellationToken token)
    {
        var query = TransactionQuery(ownerId, budgetSpaceId);
        if (from is not null) query = query.Where(item => item.OccurredOn >= from.Value);
        if (to is not null) query = query.Where(item => item.OccurredOn <= to.Value);
        query = query.OrderByDescending(item => item.OccurredOn).ThenByDescending(item => item.CreatedAtUtc).ThenByDescending(item => item.Id);
        if (take is not null) query = query.Take(take.Value);
        return query.ToListAsync(token);
    }

    public Task<List<FinancialTransaction>> GetTransactionsAsync(
        string ownerId,
        DateOnly? from,
        DateOnly? to,
        int? take,
        CancellationToken token)
        => GetTransactionsAsync(ownerId, from, to, take, null, token);

    public async Task<FinancialTransaction?> CreateTransactionAsync(string ownerId, TransactionRequest request,
        CancellationToken token)
    {
        var account = await database.Accounts.Include(item => item.BudgetSpace)
            .SingleOrDefaultAsync(item => item.Id == request.AccountId && item.BudgetSpace!.OwnerId == ownerId, token);
        var category = await database.Categories.FindAsync([request.CategoryId], token);
        if (account is null || category is null || !account.IsActive || !category.IsActive ||
            category.BudgetSpaceId != account.BudgetSpaceId || category.AppliesTo != request.Kind) return null;
        var item = new FinancialTransaction
        {
            AccountId = account.Id, CategoryId = category.Id, Kind = request.Kind, Amount = request.Amount,
            OccurredOn = request.OccurredOn, Description = request.Description?.Trim()
        };
        database.Transactions.Add(item);
        await database.SaveChangesAsync(token);
        return item;
    }

    public async Task<FinancialTransaction?> UpdateTransactionAsync(string ownerId, Guid transactionId,
        TransactionRequest request, CancellationToken token)
    {
        var item = await database.Transactions.Include(row => row.Account).ThenInclude(account => account!.BudgetSpace)
            .SingleOrDefaultAsync(row => row.Id == transactionId && row.Account!.BudgetSpace!.OwnerId == ownerId, token);
        if (item is null || item.TransferId is not null) return null;
        var account = await database.Accounts.Include(row => row.BudgetSpace).SingleOrDefaultAsync(row =>
            row.Id == request.AccountId && row.BudgetSpace!.OwnerId == ownerId && row.IsActive, token);
        var category = await database.Categories.Include(row => row.ParentCategory).SingleOrDefaultAsync(row =>
            row.Id == request.CategoryId && row.IsActive, token);
        if (account is null || category is null || category.BudgetSpaceId != account.BudgetSpaceId || category.AppliesTo != request.Kind) return null;
        item.AccountId = account.Id;
        item.CategoryId = category.Id;
        item.Kind = request.Kind;
        item.Amount = request.Amount;
        item.OccurredOn = request.OccurredOn;
        item.Description = request.Description?.Trim();
        item.Account = account;
        item.Category = category;
        await database.SaveChangesAsync(token);
        return item;
    }

    public async Task<bool> DeleteTransactionAsync(string ownerId, Guid transactionId, CancellationToken token)
    {
        var item = await database.Transactions.Include(row => row.Account).ThenInclude(account => account!.BudgetSpace)
            .SingleOrDefaultAsync(row => row.Id == transactionId && row.Account!.BudgetSpace!.OwnerId == ownerId, token);
        if (item is null || item.TransferId is not null) return false;
        database.Transactions.Remove(item);
        await database.SaveChangesAsync(token);
        return true;
    }

    public async Task<Transfer?> CreateTransferAsync(string ownerId, TransferRequest request, CancellationToken token)
    {
        var accounts = await database.Accounts.Include(account => account.BudgetSpace).Where(account =>
            (account.Id == request.SourceAccountId || account.Id == request.DestinationAccountId) &&
            account.BudgetSpace!.OwnerId == ownerId && account.IsActive).ToListAsync(token);
        if (accounts.Count != 2) return null;
        var transfer = new Transfer
        {
            SourceAccountId = request.SourceAccountId, DestinationAccountId = request.DestinationAccountId,
            Amount = request.Amount, OccurredOn = request.OccurredOn, Description = request.Description?.Trim()
        };
        database.Transfers.Add(transfer);
        database.Transactions.AddRange(
            new FinancialTransaction
            {
                AccountId = transfer.SourceAccountId, Transfer = transfer, Kind = TransactionKind.TransferDebit,
                Amount = transfer.Amount, OccurredOn = transfer.OccurredOn, Description = transfer.Description
            },
            new FinancialTransaction
            {
                AccountId = transfer.DestinationAccountId, Transfer = transfer, Kind = TransactionKind.TransferCredit,
                Amount = transfer.Amount, OccurredOn = transfer.OccurredOn, Description = transfer.Description
            });
        await database.SaveChangesAsync(token);
        return transfer;
    }

    private IQueryable<FinancialTransaction> TransactionQuery(string ownerId, Guid? budgetSpaceId = null)
    {
        return database.Transactions.AsNoTracking()
            .Include(item => item.Account)
            .Include(item => item.Category).ThenInclude(category => category!.ParentCategory)
            .Where(item => item.Account!.BudgetSpace!.OwnerId == ownerId &&
                (!budgetSpaceId.HasValue || item.Account.BudgetSpaceId == budgetSpaceId.Value));
    }
}
