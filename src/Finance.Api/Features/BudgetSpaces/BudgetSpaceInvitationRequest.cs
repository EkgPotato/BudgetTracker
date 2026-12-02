using Finance.Domain.Enums;

namespace Finance.Api.Features.BudgetSpaces;

public sealed record BudgetSpaceInvitationRequest(string? Email, BudgetSpaceRole Role);
