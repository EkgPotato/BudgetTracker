using Finance.Api.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Finance.Api.Features.BudgetSpaces;

[Route(AuthenticatedRoutes.BudgetSpaces)]
public sealed class BudgetSpaceSharingController(BudgetSpaceSharingService sharing) : AuthenticatedController
{
    [HttpGet("{spaceId:guid}/sharing")]
    public async Task<ActionResult<BudgetSpaceSharingResponse>> Get(Guid spaceId, CancellationToken token)
        => Ok(await sharing.GetAsync(UserId, spaceId, token));

    [HttpPost("{spaceId:guid}/invitations")]
    [EnableRateLimiting("authenticated-email")]
    public async Task<IActionResult> Invite(Guid spaceId, BudgetSpaceInvitationRequest request, CancellationToken token)
    {
        await sharing.InviteAsync(UserId, spaceId, request, token);
        return NoContent();
    }

    [HttpPost("{spaceId:guid}/invitations/{invitationId:guid}/resend")]
    [EnableRateLimiting("authenticated-email")]
    public async Task<IActionResult> Resend(Guid spaceId, Guid invitationId, CancellationToken token)
    {
        await sharing.ResendAsync(UserId, spaceId, invitationId, token);
        return NoContent();
    }

    [HttpDelete("{spaceId:guid}/invitations/{invitationId:guid}")]
    public async Task<IActionResult> Revoke(Guid spaceId, Guid invitationId, CancellationToken token)
    {
        await sharing.RevokeInvitationAsync(UserId, spaceId, invitationId, token);
        return NoContent();
    }

    [HttpPut("{spaceId:guid}/members/{memberId}")]
    public async Task<IActionResult> ChangeRole(Guid spaceId, string memberId, BudgetSpaceRoleRequest request,
        CancellationToken token)
    {
        await sharing.ChangeRoleAsync(UserId, spaceId, memberId, request.Role, token);
        return NoContent();
    }

    [HttpDelete("{spaceId:guid}/members/{memberId}")]
    public async Task<IActionResult> RemoveMember(Guid spaceId, string memberId, CancellationToken token)
    {
        await sharing.RemoveMemberAsync(UserId, spaceId, memberId, token);
        return NoContent();
    }

    [HttpDelete("{spaceId:guid}/membership")]
    public async Task<IActionResult> Leave(Guid spaceId, CancellationToken token)
    {
        await sharing.LeaveAsync(UserId, spaceId, token);
        return NoContent();
    }

    [HttpPost("invitations/accept")]
    public async Task<ActionResult<BudgetSpaceInvitationAcceptanceResponse>> Accept(BudgetSpaceInvitationAcceptanceRequest request,
        CancellationToken token)
        => Ok(await sharing.AcceptAsync(UserId, request, token));

    [HttpGet("invitations")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<IReadOnlyList<ReceivedBudgetSpaceInvitationResponse>>> GetReceived(CancellationToken token)
        => Ok(await sharing.GetReceivedAsync(UserId, token));

    [HttpPost("invitations/{invitationId:guid}/accept")]
    public async Task<ActionResult<BudgetSpaceInvitationAcceptanceResponse>> AcceptReceived(Guid invitationId, CancellationToken token)
        => Ok(await sharing.AcceptReceivedAsync(UserId, invitationId, token));
}
