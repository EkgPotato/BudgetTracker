using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Infrastructure.Data;

namespace Finance.Api.Features.BudgetSpaces;

internal static class BudgetSpaceQueries
{
    public static IQueryable<Guid> AccessibleSpaces(this FinanceDbContext database, string userId, bool ownerOnly = false)
    {
        var members = database.BudgetSpaceMembers.Where(member => member.UserId == userId && member.BudgetSpace!.IsActive);
        members = ownerOnly
            ? members.Where(member => member.Role == BudgetSpaceRole.Owner)
            : members.Where(member => member.Role == BudgetSpaceRole.Owner || member.Role == BudgetSpaceRole.Editor);
        return members.Select(member => member.BudgetSpaceId);
    }

    public static IQueryable<Guid> ReadableSpaces(this FinanceDbContext database, string userId, Guid? budgetSpaceId)
        => budgetSpaceId is Guid id
            ? database.AccessibleSpaces(userId).Where(spaceId => spaceId == id)
            : database.AccessibleSpaces(userId, ownerOnly: true);

    public static IQueryable<Account> WritableAccounts(this FinanceDbContext database, string userId)
    {
        var spaces = database.AccessibleSpaces(userId);
        return database.Accounts.Where(account => account.IsActive && spaces.Contains(account.BudgetSpaceId));
    }
}
