using Finance.Api.Errors;
using Finance.Api.Features.Accounts.Contracts;

namespace Finance.Api.Features.Accounts.Validators;

/// <summary>Checks whether the current user may perform an account operation.</summary>
public interface IAccountOperationValidator
{
    /// <summary>Requires an active account in a space owned by the user.</summary>
    Task<ValidationResult> ValidateArchiveAsync(string userId, Guid accountId, CancellationToken token);

    /// <summary>Checks the new account fields, space ownership and name availability.</summary>
    Task<ValidationResult> ValidateCreateAsync(string userId, CreateAccountRequest request, CancellationToken token);

    /// <summary>Checks whether the user may read an active account.</summary>
    Task<ValidationResult> ValidateGetAccountAsync(string userId, Guid accountId, CancellationToken token);

    /// <summary>Checks read access when a specific budget space is requested.</summary>
    Task<ValidationResult> ValidateGetAccountsAsync(string userId, Guid? budgetSpaceId, CancellationToken token);

    /// <summary>Checks the editable fields, ownership, the original space and name availability.</summary>
    Task<ValidationResult> ValidateUpdateAsync(
        string userId,
        Guid accountId,
        UpdateAccountRequest request,
        CancellationToken token);
}