using Finance.Api.Features.BudgetSpaces;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Finance.Domain.Entities;
using Finance.Domain.Enums;

namespace Finance.Api.Features.Transfers;

public sealed class TransfersService(FinanceDbContext database)
{
    public async Task<IReadOnlyList<TransferAccountResponse>> GetTransferAccountsAsync(string userId, CancellationToken token)
    {
        return await database.WritableAccounts(userId).AsNoTracking()
            .OrderBy(account => account.BudgetSpace!.Name).ThenBy(account => account.Name)
            .Select(account => new TransferAccountResponse(account.Id, account.Name, account.BudgetSpaceId, account.BudgetSpace!.Name))
            .ToListAsync(token);
    }

    public Task<Transfer?> CreateTransferAsync(string ownerId, TransferRequest request, CancellationToken token)
        => database.RunCategoryMutationAsync<Transfer?>(async () =>
    {
        var accountCount = await database.WritableAccounts(ownerId).CountAsync(account =>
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
    }, token);
}
