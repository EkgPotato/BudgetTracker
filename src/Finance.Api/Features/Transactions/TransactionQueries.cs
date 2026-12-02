using Finance.Api.Features.BudgetSpaces;
using Finance.Domain.Entities;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Features.Transactions;

internal static class TransactionQueries
{
    public static IQueryable<FinancialTransaction> ReadableTransactions(this FinanceDbContext database, string userId, Guid? budgetSpaceId)
    {
        var spaces = database.ReadableSpaces(userId, budgetSpaceId);
        return database.Transactions.AsNoTracking()
            .Include(item => item.Account)
            .Include(item => item.Category).ThenInclude(category => category!.ParentCategory)
            .Where(item => spaces.Contains(item.Account!.BudgetSpaceId));
    }
}
