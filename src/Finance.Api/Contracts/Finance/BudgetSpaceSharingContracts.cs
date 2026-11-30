using Finance.Domain.Enums;

namespace Finance.Api.Contracts.Finance;

public sealed record BudgetSpaceMemberResponse(string UserId, string DisplayName, BudgetSpaceRole Role);
public sealed record BudgetSpaceInvitationResponse(Guid Id, string Email, BudgetSpaceRole Role, DateTimeOffset ExpiresAtUtc);
public sealed record BudgetSpaceSharingResponse(
    IReadOnlyList<BudgetSpaceMemberResponse> Members,
    IReadOnlyList<BudgetSpaceInvitationResponse> Invitations);
public sealed record BudgetSpaceInvitationRequest(string? Email, BudgetSpaceRole Role);
public sealed record BudgetSpaceInvitationAcceptanceRequest(string? Token);
public sealed record BudgetSpaceInvitationAcceptanceResponse(Guid BudgetSpaceId);
public sealed record BudgetSpaceRoleRequest(BudgetSpaceRole Role);
