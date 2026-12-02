using Finance.Domain.Enums;

namespace Finance.Api.Features.Reports;

public sealed record ReportCategoryResponse(
    TransactionKind Kind,
    Guid? CategoryId,
    string? Category,
    decimal Total,
    int Count);
