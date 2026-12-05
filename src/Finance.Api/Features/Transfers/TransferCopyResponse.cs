namespace Finance.Api.Features.Transfers;

public sealed record TransferCopyResponse(Guid SourceAccountId, Guid DestinationAccountId, decimal Amount,
    string? Description, bool ShareNote);
