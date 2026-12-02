using Finance.Api.Errors;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Features.BudgetSpaces;

public sealed class BudgetSpaceAccess(FinanceDbContext database)
{
    public async Task EnsureReadableAsync(string userId, Guid? budgetSpaceId, CancellationToken token)
    {
        if (budgetSpaceId is Guid id &&
            !await database.AccessibleSpaces(userId).AnyAsync(spaceId => spaceId == id, token))
            throw new ApiProblemException(StatusCodes.Status404NotFound, "BudgetSharingNotFound");
    }
}
