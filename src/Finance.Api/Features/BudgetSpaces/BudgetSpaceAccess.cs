using Finance.Api.Errors;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Features.BudgetSpaces;

/// <summary>Checks membership and ownership of active budget spaces.</summary>
public sealed class BudgetSpaceAccess(FinanceDbContext database) : IBudgetSpaceAccess
{
    /// <inheritdoc />
    public async Task<bool> CanReadAsync(string userId, Guid? budgetSpaceId, CancellationToken token)
    {
        return budgetSpaceId is not Guid id
            || await database.AccessibleSpaces(userId).AnyAsync(spaceId => spaceId == id, token);
    }

    /// <inheritdoc />
    public async Task EnsureReadableAsync(string userId, Guid? budgetSpaceId, CancellationToken token)
    {
        if (!await CanReadAsync(userId, budgetSpaceId, token))
        {
            throw new ApiProblemException(StatusCodes.Status404NotFound, ApiErrorCodes.BudgetSharingNotFound);
        }
    }

    /// <inheritdoc />
    public Task<bool> IsOwnerAsync(string userId, Guid budgetSpaceId, CancellationToken token)
    {
        return database.AccessibleSpaces(userId, ownerOnly: true).AnyAsync(id => id == budgetSpaceId, token);
    }
}