namespace Finance.Api.Features.Transfers;

public sealed record TransferAccountResponse(Guid Id, string Name, Guid BudgetSpaceId, string BudgetSpaceName);
