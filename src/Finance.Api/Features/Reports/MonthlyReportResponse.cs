namespace Finance.Api.Features.Reports;

public sealed record MonthlyReportResponse(
    int Year,
    int Month,
    decimal Income,
    decimal Expenses,
    IReadOnlyList<ReportCategoryResponse> Categories);
