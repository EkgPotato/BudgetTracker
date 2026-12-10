using Finance.Api.Errors;
using Finance.Api.Features.Accounts.Contracts;
using Finance.Api.Features.Accounts.Services;
using Finance.Api.Features.BudgetSpaces;
using Finance.Api.Validators;
using Finance.Domain.Enums;

namespace Finance.Api.Features.Accounts.Validators;

/// <summary>Validates account fields before checking permissions and name availability.</summary>
public sealed class AccountOperationValidator(IAccountsService accounts, IBudgetSpaceAccess access)
    : IAccountOperationValidator
{
    /// <inheritdoc />
    public async Task<ValidationResult> ValidateArchiveAsync(string userId, Guid accountId, CancellationToken token)
    {
        var spaceId = await accounts.GetAccountSpaceIdAsync(
            userId: userId,
            accountId: accountId,
            ownerOnly: true,
            token: token);

        return spaceId.HasValue
            ? ValidationResult.Success
            : ValidationResult.Failure(StatusCodes.Status404NotFound, ApiErrorCodes.AccountNotFound);
    }

    /// <inheritdoc />
    public async Task<ValidationResult> ValidateCreateAsync(
        string userId,
        CreateAccountRequest request,
        CancellationToken token)
    {
        var fields = ValidateFields(
            name: request.Name,
            type: request.Type,
            description: request.Description,
            openingBalance: request.OpeningBalance);

        if (!fields.IsSuccess)
        {
            return fields;
        }

        if (!await access.IsOwnerAsync(userId, request.BudgetSpaceId, token))
        {
            return ValidationResult.Failure(StatusCodes.Status404NotFound, ApiErrorCodes.BudgetSharingNotFound);
        }

        return await ValidateNameAsync(
            budgetSpaceId: request.BudgetSpaceId,
            name: request.Name!,
            accountId: null,
            token: token);
    }

    /// <inheritdoc />
    public async Task<ValidationResult> ValidateGetAccountAsync(string userId, Guid accountId, CancellationToken token)
    {
        var spaceId = await accounts.GetAccountSpaceIdAsync(
            userId: userId,
            accountId: accountId,
            ownerOnly: false,
            token: token);

        return spaceId.HasValue
            ? ValidationResult.Success
            : ValidationResult.Failure(StatusCodes.Status404NotFound, ApiErrorCodes.AccountNotFound);
    }

    /// <inheritdoc />
    public async Task<ValidationResult> ValidateGetAccountsAsync(
        string userId,
        Guid? budgetSpaceId,
        CancellationToken token)
    {
        var canRead = await access.CanReadAsync(userId, budgetSpaceId, token);
        return canRead
            ? ValidationResult.Success
            : ValidationResult.Failure(StatusCodes.Status404NotFound, ApiErrorCodes.BudgetSharingNotFound);
    }

    /// <inheritdoc />
    public async Task<ValidationResult> ValidateUpdateAsync(
        string userId,
        Guid accountId,
        UpdateAccountRequest request,
        CancellationToken token)
    {
        var fields = ValidateFields(
            name: request.Name,
            type: request.Type,
            description: request.Description);

        if (!fields.IsSuccess)
        {
            return fields;
        }

        var spaceId = await accounts.GetAccountSpaceIdAsync(
            userId: userId,
            accountId: accountId,
            ownerOnly: true,
            token: token);

        if (spaceId != request.BudgetSpaceId)
        {
            return ValidationResult.Failure(StatusCodes.Status404NotFound, ApiErrorCodes.AccountNotFound);
        }

        return await ValidateNameAsync(
            budgetSpaceId: request.BudgetSpaceId,
            name: request.Name!,
            accountId: accountId,
            token: token);
    }

    /// <summary>Collects all invalid fields so the client can correct them in one request.</summary>
    private static ValidationResult ValidateFields(
        string? name,
        AccountType type,
        string? description,
        decimal? openingBalance = null)
    {
        var errors = new List<(string Code, string? Field)>();
        if (description?.Length > InputLimits.DescriptionLength)
        {
            errors.Add((AccountValidationMessages.AccountDescriptionTooLong, nameof(CreateAccountRequest.Description)));
        }

        if (string.IsNullOrWhiteSpace(name) || name.Length > InputLimits.NameLength)
        {
            errors.Add((AccountValidationMessages.AccountNameRequired, nameof(CreateAccountRequest.Name)));
        }

        if (type is not (AccountType.Bank or AccountType.Savings))
        {
            errors.Add((AccountValidationMessages.AccountTypeInvalid, nameof(CreateAccountRequest.Type)));
        }

        if (openingBalance is { } amount && !InputLimits.IsValidAmount(amount))
        {
            errors.Add((AccountValidationMessages.OpeningBalanceInvalid, nameof(CreateAccountRequest.OpeningBalance)));
        }

        return ValidationResult.FromErrors(StatusCodes.Status400BadRequest, errors);
    }

    /// <summary>Checks uniqueness only after access to the target space has been established.</summary>
    private async Task<ValidationResult> ValidateNameAsync(
        Guid budgetSpaceId,
        string name,
        Guid? accountId,
        CancellationToken token)
    {
        var isNameTaken = await accounts.IsNameTakenAsync(
            budgetSpaceId: budgetSpaceId,
            name: name,
            accountId: accountId,
            token: token);

        return isNameTaken
            ? ValidationResult.Failure(StatusCodes.Status409Conflict, ApiErrorCodes.AccountNameAlreadyExists)
            : ValidationResult.Success;
    }
}