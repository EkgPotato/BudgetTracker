using Finance.Api.Auth;
using Finance.Api.Features.BudgetSpaces;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Features.Accounts;

[Route(AuthenticatedRoutes.Accounts)]
public sealed class AccountsController(AccountsService accounts, BudgetSpaceAccess access) : AuthenticatedController
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AccountResponse>>> GetAccounts([FromQuery] Guid? budgetSpaceId,
        CancellationToken token)
    {
        await access.EnsureReadableAsync(UserId, budgetSpaceId, token);
        return Ok(await accounts.GetAccountBalancesAsync(UserId, budgetSpaceId, token));
    }

    [HttpPost]
    public async Task<ActionResult<AccountResponse>> CreateAccount(CreateAccountRequest request, CancellationToken token)
    {
        var account = await accounts.CreateAccountAsync(UserId, request, token);
        return account is null ? NotFound() : Created($"/api/accounts/{account.Id}", account);
    }

    [HttpPut("{accountId:guid}")]
    public async Task<ActionResult<AccountResponse>> UpdateAccount(Guid accountId, UpdateAccountRequest request,
        CancellationToken token)
    {
        var account = await accounts.UpdateAccountAsync(UserId, accountId, request, token);
        return account is null ? NotFound() : Ok(account);
    }

    [HttpDelete("{accountId:guid}")]
    public async Task<IActionResult> ArchiveAccount(Guid accountId, CancellationToken token)
        => await accounts.ArchiveAccountAsync(UserId, accountId, token) ? NoContent() : NotFound();
}