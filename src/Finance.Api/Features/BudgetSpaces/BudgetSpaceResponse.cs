using Finance.Domain.Enums;

namespace Finance.Api.Features.BudgetSpaces;

public sealed record BudgetSpaceResponse(Guid Id, string Name, bool IsActive, BudgetSpaceRole Role, bool IsShared);
