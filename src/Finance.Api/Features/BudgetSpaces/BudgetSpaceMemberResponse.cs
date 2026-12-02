using Finance.Domain.Enums;

namespace Finance.Api.Features.BudgetSpaces;

public sealed record BudgetSpaceMemberResponse(string UserId, string DisplayName, BudgetSpaceRole Role);
