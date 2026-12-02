namespace Finance.Api.Features.Transactions;

public sealed record TransactionPageResponse(
    IReadOnlyList<TransactionResponse> Items,
    int Total,
    int Offset,
    int Limit);
