using System.Security.Claims;
using Finance.Api.Contracts.Finance;
using Finance.Api.Managers;
using Finance.Api.Validators;
using Finance.Localization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public sealed class FinanceController(IFinanceManager manager, FinanceRequestValidator validator) : ControllerBase
{
    private string? OwnerId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");

    [HttpGet("budget-spaces")]
    public Task<IActionResult> GetSpaces(CancellationToken token)
    {
        return WithOwnerAsync(ownerId => manager.GetSpacesAsync(ownerId, token));
    }

    [HttpPost("budget-spaces")]
    public async Task<IActionResult> CreateSpace(BudgetSpaceRequest request, CancellationToken token)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        if (OwnerId is null) return Unauthorized();

        try
        {
            var response = await manager.CreateSpaceAsync(OwnerId, request, token);
            return Created($"/api/budget-spaces/{response.Id}", response);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpGet("accounts")]
    public Task<IActionResult> GetAccounts([FromQuery] Guid? budgetSpaceId, CancellationToken token)
    {
        return WithOwnerAsync(ownerId => manager.GetAccountsAsync(ownerId, budgetSpaceId, token));
    }

    [HttpPost("accounts")]
    public async Task<IActionResult> CreateAccount(AccountRequest request, CancellationToken token)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        if (OwnerId is null) return Unauthorized();

        var response = await manager.CreateAccountAsync(OwnerId, request, token);
        return response is null ? NotFound() : Created($"/api/accounts/{response.Id}", response);
    }

    [HttpPut("accounts/{accountId:guid}")]
    public async Task<IActionResult> UpdateAccount(Guid accountId, AccountRequest request, CancellationToken token)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        if (OwnerId is null) return Unauthorized();
        var response = await manager.UpdateAccountAsync(OwnerId, accountId, request, token);
        return response is null ? NotFound() : Ok(response);
    }

    [HttpDelete("accounts/{accountId:guid}")]
    public async Task<IActionResult> ArchiveAccount(Guid accountId, CancellationToken token)
    {
        if (OwnerId is null) return Unauthorized();
        return await manager.ArchiveAccountAsync(OwnerId, accountId, token) ? NoContent() : NotFound();
    }

    [HttpGet("categories")]
    public Task<IActionResult> GetCategories([FromQuery] Guid? budgetSpaceId, CancellationToken token)
    {
        return WithOwnerAsync(ownerId => manager.GetCategoriesAsync(ownerId, budgetSpaceId, token));
    }

    [HttpPost("categories")]
    public async Task<IActionResult> CreateCategory(CategoryRequest request, CancellationToken token)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        if (OwnerId is null) return Unauthorized();

        var response = await manager.CreateCategoryAsync(OwnerId, request, token);
        return response is null ? NotFound() : Created($"/api/categories/{response.Id}", response);
    }

    [HttpPut("categories/{categoryId:guid}")]
    public async Task<IActionResult> UpdateCategory(Guid categoryId, CategoryRequest request, CancellationToken token)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        if (OwnerId is null) return Unauthorized();
        var response = await manager.UpdateCategoryAsync(OwnerId, categoryId, request, token);
        return response is null ? NotFound() : Ok(response);
    }

    [HttpDelete("categories/{categoryId:guid}")]
    public async Task<IActionResult> DeleteCategory(Guid categoryId, CancellationToken token)
    {
        if (OwnerId is null) return Unauthorized();
        return await manager.DeleteCategoryAsync(OwnerId, categoryId, token) ? NoContent() : Conflict(new
        {
            message = "A category with assigned transactions cannot be deleted."
        });
    }

    [HttpGet("transactions")]
    public Task<IActionResult> GetTransactions([FromQuery] Guid? budgetSpaceId, CancellationToken token)
    {
        return WithOwnerAsync(ownerId => manager.GetTransactionsAsync(ownerId, budgetSpaceId, token));
    }

    [HttpGet("transactions/page")]
    public async Task<IActionResult> GetTransactionPage([FromQuery] TransactionPageQuery query, CancellationToken token)
    {
        if (OwnerId is null) return Unauthorized();
        if (query.Offset < 0 || query.Limit is < 1 or > 100 || query.From > query.To ||
            query.Kinds.Any(kind => !Enum.IsDefined(kind))) return BadRequest();
        return Ok(await manager.GetTransactionPageAsync(OwnerId, query, token));
    }

    [HttpPost("transactions")]
    public async Task<IActionResult> CreateTransaction(TransactionRequest request, CancellationToken token)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        if (OwnerId is null) return Unauthorized();

        var response = await manager.CreateTransactionAsync(OwnerId, request, token);
        return response is null ? BadRequest() : Created($"/api/transactions/{response.Id}", response);
    }

    [HttpPut("transactions/{transactionId:guid}")]
    public async Task<IActionResult> UpdateTransaction(Guid transactionId, TransactionRequest request, CancellationToken token)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        if (OwnerId is null) return Unauthorized();
        var response = await manager.UpdateTransactionAsync(OwnerId, transactionId, request, token);
        return response is null ? BadRequest() : Ok(response);
    }

    [HttpDelete("transactions/{transactionId:guid}")]
    public async Task<IActionResult> DeleteTransaction(Guid transactionId, CancellationToken token)
    {
        if (OwnerId is null) return Unauthorized();
        return await manager.DeleteTransactionAsync(OwnerId, transactionId, token) ? NoContent() : NotFound();
    }

    [HttpPost("transfers")]
    public async Task<IActionResult> CreateTransfer(TransferRequest request, CancellationToken token)
    {
        var errors = validator.Validate(request);
        if (errors.Count > 0) return ValidationProblem(new ValidationProblemDetails(errors));
        if (OwnerId is null) return Unauthorized();

        var response = await manager.CreateTransferAsync(OwnerId, request, token);
        return response is null ? BadRequest() : Created($"/api/transfers/{response.Id}", response);
    }

    [HttpGet("dashboard")]
    public Task<IActionResult> GetDashboard([FromQuery] Guid? budgetSpaceId, CancellationToken token)
    {
        return WithOwnerAsync(ownerId => manager.DashboardAsync(ownerId, budgetSpaceId, token));
    }

    [HttpGet("reports/monthly")]
    public async Task<IActionResult> GetMonthlyReport(int year, int month, [FromQuery] Guid? budgetSpaceId, CancellationToken token)
    {
        if (OwnerId is null) return Unauthorized();
        if (year is < 1 or > 9999 || month is < 1 or > 12 || (year == 9999 && month == 12)) return BadRequest();

        return Ok(await manager.MonthlyReportAsync(OwnerId, year, month, budgetSpaceId, token));
    }

    [HttpGet("reports")]
    public async Task<IActionResult> GetReport([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] Guid? budgetSpaceId, CancellationToken token)
    {
        if (OwnerId is null) return Unauthorized();
        if (from is null || to is null || from > to)
            return BadRequest(new { message = ValidationMessages.Get("DateRangeInvalid") });

        return Ok(await manager.ReportAsync(OwnerId, from.Value, to.Value, budgetSpaceId, token));
    }

    private async Task<IActionResult> WithOwnerAsync<T>(Func<string, Task<T>> action)
    {
        if (OwnerId is null) return Unauthorized();
        return Ok(await action(OwnerId));
    }
}
