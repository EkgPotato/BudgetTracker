using System.Globalization;
using Finance.Api.Api;
using Finance.Api.Errors;
using Finance.Api.Validators;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Features.BudgetPlanning;

public sealed record CategoryLimitResponse(Guid CategoryId, string CategoryName, decimal Planned, decimal Spent,
    decimal Remaining, Guid Version, string? Description);
public sealed record CategoryLimitRequest(decimal Planned, Guid? Version = null, string? Description = null);

[Route("api/budget-spaces/{walletId:guid}/category-limits")]
public sealed class CategoryLimitsController(CategoryLimitsService limits) : AuthenticatedController
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CategoryLimitResponse>>> Get(Guid walletId, string month,
        CancellationToken token)
        => Ok(await limits.ListAsync(UserId, walletId, ParseMonth(month), token));

    [HttpPut("{categoryId:guid}")]
    public async Task<IActionResult> Save(Guid walletId, Guid categoryId, string month, CategoryLimitRequest request,
        CancellationToken token)
    {
        if (request.Planned <= 0 || !InputLimits.IsValidAmount(request.Planned))
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "CategoryLimitAmountInvalid");
        if (request.Description?.Length > InputLimits.DescriptionLength)
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "CategoryLimitDescriptionTooLong");
        await limits.SaveAsync(UserId, walletId, categoryId, ParseMonth(month), request, token);
        return NoContent();
    }

    [HttpDelete("{categoryId:guid}")]
    public async Task<IActionResult> Remove(Guid walletId, Guid categoryId, string month, Guid version,
        CancellationToken token)
    {
        await limits.RemoveAsync(UserId, walletId, categoryId, ParseMonth(month), version, token);
        return NoContent();
    }

    [HttpPost("copy-from-previous")]
    public async Task<IActionResult> CopyFromPrevious(Guid walletId, string month, CancellationToken token)
    {
        await limits.CopyFromPreviousAsync(UserId, walletId, ParseMonth(month), token);
        return NoContent();
    }

    private static DateOnly ParseMonth(string month)
    {
        if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None,
                out var date) || date == DateOnly.MinValue || date == new DateOnly(9999, 12, 1))
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "DateRangeInvalid");
        return date;
    }
}
