using Finance.Api.Errors;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Features.BudgetSpaces;

/// <summary>Checks membership and ownership of active budget spaces.</summary>
public sealed class BudgetSpaceAccess(FinanceDbContext database)
{
    /// <summary>Allows the default owner view or a specific active space accessible to the user.</summary>
    public async Task<bool> CanReadAsync(string userId, Guid? budgetSpaceId, CancellationToken token)
    {
        return budgetSpaceId is not Guid id
            || await database.AccessibleSpaces(userId).AnyAsync(spaceId => spaceId == id, token);
    }

    /// <summary>Rejects reads of a specific space inaccessible to the user.</summary>
    public async Task EnsureReadableAsync(string userId, Guid? budgetSpaceId, CancellationToken token)
    {
        if (!await CanReadAsync(userId, budgetSpaceId, token))
        {
            throw new ApiProblemException(StatusCodes.Status404NotFound, ApiErrorCodes.BudgetSharingNotFound);
        }
    }

    /// <summary>Checks whether the given user owns the requested active space.</summary>
    public Task<bool> IsOwnerAsync(string userId, Guid budgetSpaceId, CancellationToken token)
    {
        return database.AccessibleSpaces(userId, ownerOnly: true).AnyAsync(id => id == budgetSpaceId, token);
    }
}