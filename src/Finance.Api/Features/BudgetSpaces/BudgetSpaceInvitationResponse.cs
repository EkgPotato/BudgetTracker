using Finance.Domain.Enums;

namespace Finance.Api.Features.BudgetSpaces;

public sealed record BudgetSpaceInvitationResponse(Guid Id, string Email, BudgetSpaceRole Role, DateTimeOffset ExpiresAtUtc);
