namespace Finance.Api.Features.Reports;

public sealed record DateRangeReportResponse(
    DateOnly From,
    DateOnly To,
    decimal Income,
    decimal Expenses,
    IReadOnlyList<ReportCategoryResponse> Categories);
