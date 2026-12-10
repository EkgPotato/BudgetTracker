using Finance.Api.Features.Accounts.Contracts;
using Finance.Api.Features.BudgetSpaces;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Features.Accounts.Services;

/// <summary>Queries account balances and persists account changes.</summary>
public sealed class AccountsService(FinanceDbContext database) : IAccountsService
{
    /// <inheritdoc />
    public async Task<bool> ArchiveAccountAsync(string ownerId, Guid accountId, CancellationToken token)
    {
        var account = await LoadOwnedAccountAsync(ownerId, accountId, token);
        if (account is null)
        {
            return false;
        }

        account.IsActive = false;
        await database.SaveChangesAsync(token);
        return true;
    }

    /// <inheritdoc />
    public async Task<AccountResponse> CreateAccountAsync(CreateAccountRequest request, CancellationToken token)
    {
        var account = new Account
        {
            BudgetSpaceId = request.BudgetSpaceId,
            Name = request.Name!,
            Type = request.Type,
            Description = request.Description
        };
        database.Accounts.Add(account);
        if (request.OpeningBalance > 0)
        {
            database.Transactions.Add(new FinancialTransaction
            {
                Account = account,
                Amount = request.OpeningBalance.Value,
                Kind = TransactionKind.OpeningBalance,
                OccurredOn = request.OpeningBalanceDate
                    ?? DateOnly.FromDateTime(DateTime.Today),
                Description = AccountConstants.OpeningBalanceDescription
            });
        }

        await database.SaveChangesAsync(token);
        return await ReadBalanceAsync(account.Id, token);
    }

    /// <inheritdoc />
    public Task<AccountResponse?> GetAccountAsync(string userId, Guid accountId, CancellationToken token)
    {
        return ProjectBalances(ActiveAccounts(userId, ownerOnly: false).AsNoTracking()
            .Where(account => account.Id == accountId))
            .SingleOrDefaultAsync(token);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AccountResponse>> GetAccountBalancesAsync(
        string userId,
        Guid? budgetSpaceId,
        CancellationToken token)
    {
        var spaces = database.ReadableSpaces(userId, budgetSpaceId);
        return await ProjectBalances(database.Accounts.AsNoTracking()
            .Where(account => spaces.Contains(account.BudgetSpaceId) && account.IsActive)
            .OrderBy(account => account.Name))
            .ToListAsync(token);
    }

    /// <inheritdoc />
    public Task<Guid?> GetAccountSpaceIdAsync(string userId, Guid accountId, bool ownerOnly, CancellationToken token)
    {
        return ActiveAccounts(userId, ownerOnly)
            .Where(account => account.Id == accountId)
            .Select(account => (Guid?)account.BudgetSpaceId)
            .SingleOrDefaultAsync(token);
    }

    /// <inheritdoc />
    public Task<bool> IsNameTakenAsync(Guid budgetSpaceId, string name, Guid? accountId, CancellationToken token)
    {
        return database.Accounts.AnyAsync(account => account.BudgetSpaceId == budgetSpaceId
            && account.Name == name
            && account.Id != accountId, token);
    }

    /// <inheritdoc />
    public async Task<AccountResponse?> UpdateAccountAsync(
        string ownerId,
        Guid accountId,
        UpdateAccountRequest request,
        CancellationToken token)
    {
        var account = await LoadOwnedAccountAsync(ownerId, accountId, token);
        if (account is null)
        {
            return null;
        }

        account.Name = request.Name!;
        account.Type = request.Type;
        account.Description = request.Description;
        await database.SaveChangesAsync(token);
        return await ReadBalanceAsync(account.Id, token);
    }

    /// <summary>Restricts account queries to active accounts within the user's membership scope.</summary>
    private IQueryable<Account> ActiveAccounts(string userId, bool ownerOnly)
    {
        var spaces = database.AccessibleSpaces(userId, ownerOnly);
        return database.Accounts.Where(account => account.IsActive && spaces.Contains(account.BudgetSpaceId));
    }

    /// <summary>Loads the tracked account only while it remains available to the owner.</summary>
    private Task<Account?> LoadOwnedAccountAsync(string ownerId, Guid accountId, CancellationToken token)
    {
        return ActiveAccounts(ownerId, ownerOnly: true)
            .SingleOrDefaultAsync(account => account.Id == accountId, token);
    }

    /// <summary>Projects account details and signed transaction totals for the API.</summary>
    private static IQueryable<AccountResponse> ProjectBalances(IQueryable<Account> accounts)
    {
        return accounts.Select(account => new AccountResponse(
            Id: account.Id,
            Name: account.Name,
            Type: account.Type,
            Currency: account.Currency,
            IsActive: account.IsActive,
            BudgetSpaceId: account.BudgetSpaceId,
            BudgetSpaceName: account.BudgetSpace!.Name,
            Balance: account.Transactions.Sum(item => (decimal?)(
                item.Kind == TransactionKind.Expense || item.Kind == TransactionKind.TransferDebit
                    ? -item.Amount : item.Amount))
                ?? 0m,
            Description: account.Description));
    }

    /// <summary>Reads the balance including all persisted transactions for the saved account.</summary>
    private Task<AccountResponse> ReadBalanceAsync(Guid accountId, CancellationToken token)
    {
        return ProjectBalances(database.Accounts.AsNoTracking()
            .Where(account => account.Id == accountId))
            .SingleAsync(token);
    }
}