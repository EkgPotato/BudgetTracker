using Finance.Api.Features.Accounts.Contracts;

namespace Finance.Api.Features.Accounts.Services;

/// <summary>Reads account data and persists changes requested by an authorized caller.</summary>
public interface IAccountsService
{
    /// <summary>Archives an active account and reports whether a row was found.</summary>
    Task<bool> ArchiveAccountAsync(string ownerId, Guid accountId, CancellationToken token);

    /// <summary>Persists an account together with its optional opening transaction.</summary>
    Task<AccountResponse> CreateAccountAsync(CreateAccountRequest request, CancellationToken token);

    /// <summary>Returns current account details, or null if the account is no longer visible.</summary>
    Task<AccountResponse?> GetAccountAsync(string userId, Guid accountId, CancellationToken token);

    /// <summary>Returns balances in the selected space or all spaces owned by the user.</summary>
    Task<IReadOnlyList<AccountResponse>> GetAccountBalancesAsync(
        string userId,
        Guid? budgetSpaceId,
        CancellationToken token);

    /// <summary>Returns the space identifier of an active account within the requested membership scope.</summary>
    Task<Guid?> GetAccountSpaceIdAsync(string userId, Guid accountId, bool ownerOnly, CancellationToken token);

    /// <summary>Checks for a matching name in a space, excluding the account being edited.</summary>
    Task<bool> IsNameTakenAsync(Guid budgetSpaceId, string name, Guid? accountId, CancellationToken token);

    /// <summary>Updates editable fields, or returns null if the account is no longer available.</summary>
    Task<AccountResponse?> UpdateAccountAsync(
        string ownerId,
        Guid accountId,
        UpdateAccountRequest request,
        CancellationToken token);
}