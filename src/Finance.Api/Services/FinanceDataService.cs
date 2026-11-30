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
        return database.BudgetSpaces.AsNoTracking().Include(space => space.Members)
            .Where(space => AccessibleSpaces(ownerId).Contains(space.Id))
            .OrderBy(space => space.Name).ToListAsync(token);
    }

    public Task<bool> CanAccessSpaceAsync(string userId, Guid budgetSpaceId, CancellationToken token)
        => AccessibleSpaces(userId).AnyAsync(id => id == budgetSpaceId, token);

    public async Task<BudgetSpace> CreateSpaceAsync(string ownerId, BudgetSpaceRequest request, CancellationToken token)
    {
        var name = request.Name!.Trim();
        if (await database.BudgetSpaces.AnyAsync(space => space.OwnerId == ownerId && space.Name == name, token))
            throw new InvalidOperationException(ValidationMessages.Get("BudgetSpaceNameAlreadyExists"));

        var space = new BudgetSpace { OwnerId = ownerId, Name = name };
        space.Members.Add(new BudgetSpaceMember { UserId = ownerId, Role = BudgetSpaceRole.Owner });
        database.BudgetSpaces.Add(space);
        await database.SaveChangesAsync(token);
        return space;
    }

    public Task<List<Account>> GetAccountsAsync(string ownerId, Guid? budgetSpaceId, CancellationToken token)
    {
        var spaces = ReadableSpaces(ownerId, budgetSpaceId);
        return database.Accounts.AsNoTracking().Include(account => account.BudgetSpace)
            .Include(account => account.Transactions).Where(account => spaces.Contains(account.BudgetSpaceId))
            .OrderBy(account => account.Name).ToListAsync(token);
    }

    public Task<List<Account>> GetAccountsAsync(string ownerId, CancellationToken token)
        => GetAccountsAsync(ownerId, null, token);

    public async Task<IReadOnlyList<AccountResponse>> GetAccountBalancesAsync(string ownerId, Guid? budgetSpaceId, CancellationToken token)
    {
        var spaces = ReadableSpaces(ownerId, budgetSpaceId);
        return await database.Accounts.AsNoTracking()
            .Where(account => spaces.Contains(account.BudgetSpaceId) && account.IsActive)
            .OrderBy(account => account.Name)
            .Select(account => new AccountResponse(
                account.Id, account.Name, account.Type, account.Currency, account.IsActive, account.BudgetSpaceId,
                account.BudgetSpace!.Name,
                account.Transactions.Sum(item => (decimal?)(
                    item.Kind == TransactionKind.Expense || item.Kind == TransactionKind.TransferDebit
                        ? -item.Amount : item.Amount)) ?? 0m, account.Description))
            .ToListAsync(token);
    }

    public async Task<IReadOnlyList<TransferAccountResponse>> GetTransferAccountsAsync(string userId, CancellationToken token)
    {
        return await WritableAccounts(userId).AsNoTracking()
            .OrderBy(account => account.BudgetSpace!.Name).ThenBy(account => account.Name)
            .Select(account => new TransferAccountResponse(account.Id, account.Name, account.BudgetSpaceId, account.BudgetSpace!.Name))
            .ToListAsync(token);
    }

    public async Task<Account?> CreateAccountAsync(string ownerId, AccountRequest request, CancellationToken token)
    {
        var spaces = AccessibleSpaces(ownerId, ownerOnly: true);
        var space = await database.BudgetSpaces.SingleOrDefaultAsync(
            item => item.Id == request.BudgetSpaceId && spaces.Contains(item.Id), token);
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
        var spaces = AccessibleSpaces(ownerId, ownerOnly: true);
        var account = await database.Accounts.Include(item => item.BudgetSpace).Include(item => item.Transactions)
            .SingleOrDefaultAsync(item => item.Id == accountId && spaces.Contains(item.BudgetSpaceId) && item.IsActive, token);
        if (account is null || account.BudgetSpaceId != request.BudgetSpaceId) return null;
        account.Name = request.Name!.Trim();
        account.Type = request.Type;
        account.Description = request.Description?.Trim();
        await database.SaveChangesAsync(token);
        return account;
    }

    public async Task<bool> ArchiveAccountAsync(string ownerId, Guid accountId, CancellationToken token)
    {
        var spaces = AccessibleSpaces(ownerId, ownerOnly: true);
        var account = await database.Accounts.Include(item => item.BudgetSpace)
            .SingleOrDefaultAsync(item => item.Id == accountId && spaces.Contains(item.BudgetSpaceId) && item.IsActive, token);
        if (account is null) return false;
        account.IsActive = false;
        await database.SaveChangesAsync(token);
        return true;
    }

    public Task<List<Category>> GetCategoriesAsync(string ownerId, Guid? budgetSpaceId, CancellationToken token)
    {
        var spaces = ReadableSpaces(ownerId, budgetSpaceId);
        return database.Categories.AsNoTracking().Include(category => category.BudgetSpace)
            .Where(category => spaces.Contains(category.BudgetSpaceId)).OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Name).ToListAsync(token);
    }

    public Task<List<Category>> GetCategoriesAsync(string ownerId, CancellationToken token)
        => GetCategoriesAsync(ownerId, null, token);

    public async Task<Category?> CreateCategoryAsync(string ownerId, CategoryRequest request, CancellationToken token)
    {
        var validSpace = await AccessibleSpaces(ownerId, ownerOnly: true).AnyAsync(id => id == request.BudgetSpaceId, token);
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
        var spaces = AccessibleSpaces(ownerId, ownerOnly: true);
        var category = await database.Categories.Include(item => item.BudgetSpace)
            .SingleOrDefaultAsync(item => item.Id == categoryId && spaces.Contains(item.BudgetSpaceId), token);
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

    public async Task<CategoryDeleteResult> DeleteCategoryAsync(string ownerId, Guid categoryId, CancellationToken token)
    {
        var spaces = AccessibleSpaces(ownerId, ownerOnly: true);
        var category = await database.Categories.Include(item => item.BudgetSpace)
            .SingleOrDefaultAsync(item => item.Id == categoryId && spaces.Contains(item.BudgetSpaceId), token);
        if (category is null) return CategoryDeleteResult.NotFound;
        var all = await database.Categories.Where(item => item.BudgetSpaceId == category.BudgetSpaceId).ToListAsync(token);
        var ids = new HashSet<Guid> { category.Id };
        while (all.Where(item => item.ParentCategoryId is not null && ids.Contains(item.ParentCategoryId.Value))
                   .Select(item => item.Id).Where(ids.Add).Any()) { }
        if (await database.Transactions.AnyAsync(item => item.CategoryId.HasValue && ids.Contains(item.CategoryId.Value), token))
            return CategoryDeleteResult.InUse;
        database.Categories.RemoveRange(all.Where(item => ids.Contains(item.Id)));
        await database.SaveChangesAsync(token);
        return CategoryDeleteResult.Deleted;
    }

    public Task<List<FinancialTransaction>> GetTransactionsAsync(string ownerId, Guid? budgetSpaceId, CancellationToken token)
    {
        return OrderTransactions(TransactionQuery(ownerId, budgetSpaceId)).ToListAsync(token);
    }

    public Task<List<FinancialTransaction>> GetTransactionsAsync(string ownerId, CancellationToken token)
        => GetTransactionsAsync(ownerId, null, token);

    public async Task<IReadOnlyList<TransactionResponse>> GetTransactionResponsesAsync(
        string userId, Guid? budgetSpaceId, int? limit, CancellationToken token)
    {
        IQueryable<FinancialTransaction> query = OrderTransactions(TransactionQuery(userId, budgetSpaceId));
        if (limit is int take) query = query.Take(take);
        return await ProjectTransactions(query, userId).ToListAsync(token);
    }

    public async Task<TransactionPageResponse> GetTransactionPageAsync(string ownerId, TransactionPageQuery filter, CancellationToken token)
    {
        var query = TransactionQuery(ownerId, filter.BudgetSpaceId);
        if (filter.From is not null) query = query.Where(item => item.OccurredOn >= filter.From.Value);
        if (filter.To is not null) query = query.Where(item => item.OccurredOn <= filter.To.Value);
        if (filter.Kinds.Length > 0) query = query.Where(item => filter.Kinds.Contains(item.Kind));
        if (filter.AccountIds.Length > 0) query = query.Where(item => filter.AccountIds.Contains(item.AccountId));
        if (filter.CategoryIds.Length > 0) query = query.Where(item => item.CategoryId.HasValue && filter.CategoryIds.Contains(item.CategoryId.Value));

        var total = await query.CountAsync(token);
        var items = await ProjectTransactions(OrderTransactions(query).Skip(filter.Offset).Take(filter.Limit), ownerId)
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
        query = OrderTransactions(query);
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
        var account = await WritableAccounts(ownerId).SingleOrDefaultAsync(item => item.Id == request.AccountId, token);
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
    }

    public async Task<FinancialTransaction?> UpdateTransactionAsync(string ownerId, Guid transactionId,
        TransactionRequest request, CancellationToken token)
    {
        var item = await FindWritableTransactionAsync(ownerId, transactionId, token);
        if (item is null) return null;
        if (item.Version != request.Version) throw new TransactionVersionConflictException();
        var spaceId = item.Account!.BudgetSpaceId;
        var account = await WritableAccounts(ownerId).SingleOrDefaultAsync(row =>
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
    }

    public async Task<bool> DeleteTransactionAsync(string ownerId, Guid transactionId, Guid version, CancellationToken token)
    {
        var item = await FindWritableTransactionAsync(ownerId, transactionId, token);
        if (item is null) return false;
        if (item.Version != version) throw new TransactionVersionConflictException();
        database.Transactions.Remove(item);
        await SaveTransactionMutationAsync(token);
        return true;
    }

    public async Task<Transfer?> CreateTransferAsync(string ownerId, TransferRequest request, CancellationToken token)
    {
        var accountCount = await WritableAccounts(ownerId).CountAsync(account =>
            account.Id == request.SourceAccountId || account.Id == request.DestinationAccountId, token);
        if (accountCount != 2) return null;
        var transfer = new Transfer
        {
            SourceAccountId = request.SourceAccountId, DestinationAccountId = request.DestinationAccountId,
            Amount = request.Amount, OccurredOn = request.OccurredOn, Description = request.Description?.Trim(),
            IsNoteShared = request.ShareNote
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

    private IQueryable<FinancialTransaction> TransactionQuery(string userId, Guid? budgetSpaceId)
    {
        var spaces = ReadableSpaces(userId, budgetSpaceId);
        return database.Transactions.AsNoTracking()
            .Include(item => item.Account)
            .Include(item => item.Category).ThenInclude(category => category!.ParentCategory)
            .Where(item => spaces.Contains(item.Account!.BudgetSpaceId));
    }

    private static IOrderedQueryable<FinancialTransaction> OrderTransactions(IQueryable<FinancialTransaction> query)
        => query.OrderByDescending(item => item.OccurredOn).ThenByDescending(item => item.CreatedAtUtc).ThenByDescending(item => item.Id);

    private IQueryable<TransactionResponse> ProjectTransactions(IQueryable<FinancialTransaction> query, string userId)
    {
        var accessibleSpaces = AccessibleSpaces(userId);
        return query.Select(item => new TransactionResponse(
            item.Id, item.Kind, item.Amount, item.OccurredOn,
            item.Transfer == null || item.Transfer.IsNoteShared ||
                (accessibleSpaces.Contains(item.Transfer.SourceAccount!.BudgetSpaceId) &&
                 accessibleSpaces.Contains(item.Transfer.DestinationAccount!.BudgetSpaceId)) ? item.Description : null,
            item.AccountId, item.Account!.Name, item.CategoryId, item.Category == null ? null : item.Category.Name,
            item.Category == null || item.Category.ParentCategory == null ? null : item.Category.ParentCategory.Name,
            item.Version));
    }

    private Task<FinancialTransaction?> FindWritableTransactionAsync(string userId, Guid transactionId, CancellationToken token)
    {
        var spaces = AccessibleSpaces(userId);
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
        catch (DbUpdateConcurrencyException exception) { throw new TransactionVersionConflictException(exception); }
    }

    private IQueryable<Account> WritableAccounts(string userId)
    {
        var spaces = AccessibleSpaces(userId);
        return database.Accounts.Where(account => account.IsActive && spaces.Contains(account.BudgetSpaceId));
    }

    private IQueryable<Guid> ReadableSpaces(string userId, Guid? budgetSpaceId)
        => budgetSpaceId is Guid id
            ? AccessibleSpaces(userId).Where(spaceId => spaceId == id)
            : AccessibleSpaces(userId, ownerOnly: true);

    private IQueryable<Guid> AccessibleSpaces(string userId, bool ownerOnly = false)
    {
        var members = database.BudgetSpaceMembers.Where(member => member.UserId == userId && member.BudgetSpace!.IsActive);
        members = ownerOnly
            ? members.Where(member => member.Role == BudgetSpaceRole.Owner)
            : members.Where(member => member.Role == BudgetSpaceRole.Owner || member.Role == BudgetSpaceRole.Editor);
        return members.Select(member => member.BudgetSpaceId);
    }
}
