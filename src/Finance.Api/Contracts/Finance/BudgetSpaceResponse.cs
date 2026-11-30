using Finance.Domain.Enums;

namespace Finance.Api.Contracts.Finance;

public sealed record BudgetSpaceResponse(Guid Id, string Name, bool IsActive, BudgetSpaceRole Role, bool IsShared);
