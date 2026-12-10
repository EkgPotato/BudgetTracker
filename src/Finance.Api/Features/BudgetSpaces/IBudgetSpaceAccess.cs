namespace Finance.Api.Features.BudgetSpaces;

/// <summary>Checks a user's access to active budget spaces.</summary>
public interface IBudgetSpaceAccess
{
    /// <summary>Allows the default owner view or a specific active space accessible to the user.</summary>
    Task<bool> CanReadAsync(string userId, Guid? budgetSpaceId, CancellationToken token);

    /// <summary>Rejects reads of a specific space inaccessible to the user.</summary>
    Task EnsureReadableAsync(string userId, Guid? budgetSpaceId, CancellationToken token);

    /// <summary>Checks whether the given user owns the requested active space.</summary>
    Task<bool> IsOwnerAsync(string userId, Guid budgetSpaceId, CancellationToken token);
}