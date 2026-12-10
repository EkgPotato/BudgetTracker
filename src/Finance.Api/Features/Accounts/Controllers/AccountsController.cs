using Finance.Api.Auth;
using Finance.Api.Features.Accounts.Contracts;
using Finance.Api.Features.Accounts.Services;
using Finance.Api.Features.Accounts.Validators;
using Finance.Api.Helpers;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Features.Accounts.Controllers;

/// <summary>Validates account operations and returns their HTTP responses.</summary>
[Route(AuthenticatedRoutes.Accounts)]
public sealed class AccountsController(IAccountOperationValidator validator, IAccountsService accounts)
    : AuthenticatedController
{
    /// <summary>Archives an active account owned by the current user.</summary>
    [HttpDelete(AuthenticatedRoutes.AccountId)]
    public async Task<IActionResult> ArchiveAccount(Guid accountId, CancellationToken token)
    {
        var userId = UserId;
        var validation = await validator.ValidateArchiveAsync(userId, accountId, token);
        if (!validation.IsSuccess)
        {
            return this.OperationProblem(validation);
        }

        var archived = await accounts.ArchiveAccountAsync(userId, accountId, token);
        return archived ? NoContent() : NotFound();
    }

    /// <summary>Creates an account in a budget space owned by the current user.</summary>
    [HttpPost]
    public async Task<ActionResult<AccountResponse>> CreateAccount(CreateAccountRequest request, CancellationToken token)
    {
        var validation = await validator.ValidateCreateAsync(UserId, request, token);
        if (!validation.IsSuccess)
        {
            return this.OperationProblem(validation);
        }

        var account = await accounts.CreateAccountAsync(request, token);
        return CreatedAtAction(
            actionName: nameof(GetAccount),
            routeValues: new { accountId = account.Id },
            value: account);
    }

    /// <summary>Returns an active account accessible to the current user.</summary>
    [HttpGet(AuthenticatedRoutes.AccountId)]
    public async Task<ActionResult<AccountResponse>> GetAccount(Guid accountId, CancellationToken token)
    {
        var userId = UserId;
        var validation = await validator.ValidateGetAccountAsync(userId, accountId, token);
        if (!validation.IsSuccess)
        {
            return this.OperationProblem(validation);
        }

        var account = await accounts.GetAccountAsync(userId, accountId, token);
        return account is null ? NotFound() : Ok(account);
    }

    /// <summary>Returns active accounts in budget spaces accessible to the current user.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AccountResponse>>> GetAccounts(
        [FromQuery] Guid? budgetSpaceId,
        CancellationToken token)
    {
        var userId = UserId;
        var validation = await validator.ValidateGetAccountsAsync(userId, budgetSpaceId, token);
        if (!validation.IsSuccess)
        {
            return this.OperationProblem(validation);
        }

        var balances = await accounts.GetAccountBalancesAsync(userId, budgetSpaceId, token);
        return Ok(balances);
    }

    /// <summary>Updates an active account owned by the current user.</summary>
    [HttpPut(AuthenticatedRoutes.AccountId)]
    public async Task<ActionResult<AccountResponse>> UpdateAccount(
        Guid accountId,
        UpdateAccountRequest request,
        CancellationToken token)
    {
        var userId = UserId;
        var validation = await validator.ValidateUpdateAsync(
            userId: userId,
            accountId: accountId,
            request: request,
            token: token);
        if (!validation.IsSuccess)
        {
            return this.OperationProblem(validation);
        }

        var account = await accounts.UpdateAccountAsync(
            ownerId: userId,
            accountId: accountId,
            request: request,
            token: token);
        return account is null ? NotFound() : Ok(account);
    }
}