namespace Finance.Api.Contracts.Finance;

public sealed record TransferAccountResponse(Guid Id, string Name, Guid BudgetSpaceId, string BudgetSpaceName);
