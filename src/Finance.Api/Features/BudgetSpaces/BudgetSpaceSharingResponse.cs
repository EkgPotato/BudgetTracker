namespace Finance.Api.Features.BudgetSpaces;

public sealed record BudgetSpaceSharingResponse(
    IReadOnlyList<BudgetSpaceMemberResponse> Members,
    IReadOnlyList<BudgetSpaceInvitationResponse> Invitations);
