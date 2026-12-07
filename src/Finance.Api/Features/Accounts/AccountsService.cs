using Finance.Api.Features.BudgetSpaces;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Finance.Api.Errors;
using Finance.Domain.Entities;
using Finance.Domain.Enums;

namespace Finance.Api.Features.Accounts;

public sealed class AccountsService(FinanceDbContext database)
{
    public async Task<IReadOnlyList<AccountResponse>> GetAccountBalancesAsync(string ownerId, Guid? budgetSpaceId, CancellationToken token)
    {
        var spaces = database.ReadableSpaces(ownerId, budgetSpaceId);
        return await ProjectBalances(database.Accounts.AsNoTracking()
            .Where(account => spaces.Contains(account.BudgetSpaceId) && account.IsActive)
            .OrderBy(account => account.Name))
            .ToListAsync(token);
    }

    public Task<AccountResponse?> CreateAccountAsync(string ownerId, CreateAccountRequest request, CancellationToken token)
        => database.RunNamedMutationAsync<AccountResponse?>(async () =>
    {
        var spaces = database.AccessibleSpaces(ownerId, ownerOnly: true);
        if (!await spaces.AnyAsync(id => id == request.BudgetSpaceId, token)) return null;
        var name = request.Name!.Trim();
        await EnsureAccountNameAvailableAsync(request.BudgetSpaceId, name, null, token);
        var account = new Account
        {
            BudgetSpaceId = request.BudgetSpaceId,
            Name = name,
            Type = request.Type,
            Description = request.Description?.Trim()
        };
        database.Accounts.Add(account);
        if (request.OpeningBalance > 0)
            database.Transactions.Add(new FinancialTransaction
            {
                Account = account, Amount = request.OpeningBalance.Value, Kind = TransactionKind.OpeningBalance,
                OccurredOn = request.OpeningBalanceDate ?? DateOnly.FromDateTime(DateTime.Today),
                Description = "Opening balance"
            });
        await database.SaveNamedMutationAsync("AccountNameAlreadyExists", token);
        return await ReadBalanceAsync(account.Id, token);
    }, token);

    public Task<AccountResponse?> UpdateAccountAsync(string ownerId, Guid accountId, UpdateAccountRequest request, CancellationToken token)
        => database.RunNamedMutationAsync<AccountResponse?>(async () =>
    {
        var spaces = database.AccessibleSpaces(ownerId, ownerOnly: true);
        var account = await database.Accounts
            .SingleOrDefaultAsync(item => item.Id == accountId && spaces.Contains(item.BudgetSpaceId) && item.IsActive, token);
        if (account is null || account.BudgetSpaceId != request.BudgetSpaceId) return null;
        var name = request.Name!.Trim();
        await EnsureAccountNameAvailableAsync(account.BudgetSpaceId, name, account.Id, token);
        account.Name = name;
        account.Type = request.Type;
        account.Description = request.Description?.Trim();
        await database.SaveNamedMutationAsync("AccountNameAlreadyExists", token);
        return await ReadBalanceAsync(account.Id, token);
    }, token);

    public async Task<bool> ArchiveAccountAsync(string ownerId, Guid accountId, CancellationToken token)
    {
        var spaces = database.AccessibleSpaces(ownerId, ownerOnly: true);
        var account = await database.Accounts
            .SingleOrDefaultAsync(item => item.Id == accountId && spaces.Contains(item.BudgetSpaceId) && item.IsActive, token);
        if (account is null) return false;
        account.IsActive = false;
        await database.SaveChangesAsync(token);
        return true;
    }

    private Task<AccountResponse> ReadBalanceAsync(Guid accountId, CancellationToken token)
        => ProjectBalances(database.Accounts.AsNoTracking().Where(account => account.Id == accountId)).SingleAsync(token);

    private static IQueryable<AccountResponse> ProjectBalances(IQueryable<Account> accounts)
        => accounts.Select(account => new AccountResponse(
            account.Id, account.Name, account.Type, account.Currency, account.IsActive, account.BudgetSpaceId,
            account.BudgetSpace!.Name,
            account.Transactions.Sum(item => (decimal?)(
                item.Kind == TransactionKind.Expense || item.Kind == TransactionKind.TransferDebit
                    ? -item.Amount : item.Amount)) ?? 0m,
            account.Description));

    private async Task EnsureAccountNameAvailableAsync(Guid budgetSpaceId, string name, Guid? accountId,
        CancellationToken token)
    {
        var accounts = database.Accounts.Where(account => account.BudgetSpaceId == budgetSpaceId && account.Name == name);
        if (accountId is Guid id) accounts = accounts.Where(account => account.Id != id);
        if (await accounts.AnyAsync(token)) throw new ApiProblemException(409, "AccountNameAlreadyExists");
    }
}