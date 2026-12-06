using Finance.Domain.Enums;

namespace Finance.Api.Features.BudgetSpaces;

public sealed record ReceivedBudgetSpaceInvitationResponse(Guid Id, string BudgetSpaceName,
    BudgetSpaceRole Role, DateTimeOffset ExpiresAtUtc);
