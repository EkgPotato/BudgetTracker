using Finance.Api.Api;
using Finance.Api.Errors;
using Finance.Api.Features.BudgetSpaces;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Features.Reports;

[Route("api")]
public sealed class ReportsController(ReportsService reports, BudgetSpaceAccess access) : AuthenticatedController
{
    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardResponse>> GetDashboard([FromQuery] Guid? budgetSpaceId, CancellationToken token)
    {
        await access.EnsureReadableAsync(UserId, budgetSpaceId, token);
        return Ok(await reports.DashboardAsync(UserId, budgetSpaceId, token));
    }

    [HttpGet("reports/monthly")]
    public async Task<ActionResult<MonthlyReportResponse>> GetMonthlyReport(int year, int month,
        [FromQuery] Guid? budgetSpaceId, CancellationToken token)
    {
        if (year is < 1 or > 9999 || month is < 1 or > 12 || (year == 9999 && month == 12))
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "DateRangeInvalid");
        await access.EnsureReadableAsync(UserId, budgetSpaceId, token);
        return Ok(await reports.MonthlyReportAsync(UserId, year, month, budgetSpaceId, token));
    }

    [HttpGet("reports")]
    public async Task<ActionResult<DateRangeReportResponse>> GetReport([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] Guid? budgetSpaceId, CancellationToken token)
    {
        if (from is null || to is null || from > to)
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "DateRangeInvalid");
        await access.EnsureReadableAsync(UserId, budgetSpaceId, token);
        return Ok(await reports.ReportAsync(UserId, from.Value, to.Value, budgetSpaceId, token));
    }
}
