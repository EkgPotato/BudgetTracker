using System.Security.Claims;
using Finance.Api.Contracts.Finance;
using Finance.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/budget-spaces")]
public sealed class BudgetSpaceSharingController(BudgetSpaceSharingService sharing) : ControllerBase
{
    [HttpGet("{spaceId:guid}/sharing")]
    public Task<IActionResult> Get(Guid spaceId, CancellationToken token)
        => WithUserAsync(async userId => Ok(await sharing.GetAsync(userId, spaceId, token)));

    [HttpPost("{spaceId:guid}/invitations")]
    public Task<IActionResult> Invite(Guid spaceId, BudgetSpaceInvitationRequest request, CancellationToken token)
        => WithUserAsync(async userId =>
        {
            await sharing.InviteAsync(userId, spaceId, request, token);
            return NoContent();
        });

    [HttpPost("{spaceId:guid}/invitations/{invitationId:guid}/resend")]
    public Task<IActionResult> Resend(Guid spaceId, Guid invitationId, CancellationToken token)
        => WithUserAsync(async userId =>
        {
            await sharing.ResendAsync(userId, spaceId, invitationId, token);
            return NoContent();
        });

    [HttpDelete("{spaceId:guid}/invitations/{invitationId:guid}")]
    public Task<IActionResult> Revoke(Guid spaceId, Guid invitationId, CancellationToken token)
        => WithUserAsync(async userId =>
        {
            await sharing.RevokeInvitationAsync(userId, spaceId, invitationId, token);
            return NoContent();
        });

    [HttpPut("{spaceId:guid}/members/{memberId}")]
    public Task<IActionResult> ChangeRole(Guid spaceId, string memberId, BudgetSpaceRoleRequest request,
        CancellationToken token)
        => WithUserAsync(async userId =>
        {
            await sharing.ChangeRoleAsync(userId, spaceId, memberId, request.Role, token);
            return NoContent();
        });

    [HttpDelete("{spaceId:guid}/members/{memberId}")]
    public Task<IActionResult> RemoveMember(Guid spaceId, string memberId, CancellationToken token)
        => WithUserAsync(async userId =>
        {
            await sharing.RemoveMemberAsync(userId, spaceId, memberId, token);
            return NoContent();
        });

    [HttpDelete("{spaceId:guid}/membership")]
    public Task<IActionResult> Leave(Guid spaceId, CancellationToken token)
        => WithUserAsync(async userId =>
        {
            await sharing.LeaveAsync(userId, spaceId, token);
            return NoContent();
        });

    [HttpPost("invitations/accept")]
    public Task<IActionResult> Accept(BudgetSpaceInvitationAcceptanceRequest request, CancellationToken token)
        => WithUserAsync(async userId => Ok(await sharing.AcceptAsync(userId, request, token)));

    private async Task<IActionResult> WithUserAsync(Func<string, Task<IActionResult>> action)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (userId is null) return Unauthorized();
        try
        {
            return await action(userId);
        }
        catch (BudgetSpaceSharingException exception)
        {
            return StatusCode(exception.StatusCode, new { message = exception.Message });
        }
    }
}
