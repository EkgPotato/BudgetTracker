using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Finance.Api.Configuration.Smtp;
using Finance.Api.Errors;
using Finance.Api.Features.Auth;
using Finance.Api.Services;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Finance.Api.Features.BudgetSpaces;

public sealed class BudgetSpaceSharingService(
    FinanceDbContext database,
    ILookupNormalizer normalizer,
    IEmailSender emailSender,
    EmailDeliveryLimits mailLimits,
    IOptions<SmtpOptions> mailOptions,
    TimeProvider clock,
    ILogger<BudgetSpaceSharingService> logger)
{
    private static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);
    private static readonly SemaphoreSlim InMemoryMutationLock = new(1);

    public async Task<BudgetSpaceSharingResponse> GetAsync(string userId, Guid spaceId, CancellationToken token)
    {
        await RequireOwnerAsync(userId, spaceId, token);
        var members = await (from member in database.BudgetSpaceMembers.AsNoTracking()
            join user in database.Users.AsNoTracking() on member.UserId equals user.Id
            where member.BudgetSpaceId == spaceId
            orderby member.Role, user.DisplayName, member.UserId
            select new BudgetSpaceMemberResponse(member.UserId, user.DisplayName ?? user.UserName ?? user.Id, member.Role))
            .ToListAsync(token);
        var invitations = await database.BudgetSpaceInvitations.AsNoTracking()
            .Where(invite => invite.BudgetSpaceId == spaceId && invite.ClosedAtUtc == null)
            .OrderBy(invite => invite.Email)
            .Select(invite => new BudgetSpaceInvitationResponse(invite.Id, invite.Email, invite.Role, invite.ExpiresAtUtc))
            .ToListAsync(token);
        return new BudgetSpaceSharingResponse(members, invitations);
    }

    public async Task InviteAsync(string userId, Guid spaceId, BudgetSpaceInvitationRequest request,
        CancellationToken token)
    {
        ValidateRole(request.Role);
        var email = request.Email?.Trim();
        if (email is null || email.Length > 256 || !MailAddress.TryCreate(email, out var address) ||
            !string.Equals(email, address.Address, StringComparison.Ordinal))
            throw new ApiProblemException(400, "BudgetInvitationInvalidEmail");

        var normalizedEmail = normalizer.NormalizeEmail(email)!;
        if (normalizedEmail.Length > 256)
            throw new ApiProblemException(400, "BudgetInvitationInvalidEmail");

        var delivery = await MutateAsync(spaceId, async space =>
        {
            await RequireOwnerAsync(userId, spaceId, token);
            if (await EmailBelongsToMemberAsync(spaceId, normalizedEmail, token))
                throw new ApiProblemException(409, "BudgetInvitationAlreadyMember");
            if (await database.BudgetSpaceInvitations.AnyAsync(invite => invite.BudgetSpaceId == spaceId &&
                    invite.NormalizedEmail == normalizedEmail && invite.ClosedAtUtc == null, token))
                throw new ApiProblemException(409, "BudgetInvitationAlreadyPending");

            mailLimits.Require(normalizedEmail, "Invitation");
            return CreateInvitation(space, email, normalizedEmail, request.Role);
        }, token);
        await SendAsync(delivery, token);
    }

    public async Task ResendAsync(string userId, Guid spaceId, Guid invitationId, CancellationToken token)
    {
        var delivery = await MutateAsync(spaceId, async space =>
        {
            await RequireOwnerAsync(userId, spaceId, token);
            var invitation = await GetPendingInvitationAsync(spaceId, invitationId, token);
            if (await EmailBelongsToMemberAsync(spaceId, invitation.NormalizedEmail, token))
                throw new ApiProblemException(409, "BudgetInvitationAlreadyMember");
            mailLimits.Require(invitation.NormalizedEmail, "Invitation");
            invitation.ClosedAtUtc = UtcNow;
            // Close the previous pending row before inserting its replacement into the filtered unique index.
            await database.SaveChangesAsync(token);
            return CreateInvitation(space, invitation.Email, invitation.NormalizedEmail, invitation.Role);
        }, token);
        await SendAsync(delivery, token);
    }

    public Task RevokeInvitationAsync(string userId, Guid spaceId, Guid invitationId, CancellationToken token)
        => MutateAsync(spaceId, async _ =>
        {
            await RequireOwnerAsync(userId, spaceId, token);
            var invitation = await GetPendingInvitationAsync(spaceId, invitationId, token);
            invitation.ClosedAtUtc = UtcNow;
            return true;
        }, token);

    public async Task<IReadOnlyList<ReceivedBudgetSpaceInvitationResponse>> GetReceivedAsync(string userId, CancellationToken token)
    {
        var now = UtcNow;
        return await (from invitation in RecipientInvitations(userId)
            join space in database.BudgetSpaces.AsNoTracking() on invitation.BudgetSpaceId equals space.Id
            where space.IsActive && invitation.ClosedAtUtc == null && invitation.ExpiresAtUtc > now
            orderby invitation.ExpiresAtUtc, space.Name, invitation.Id
            select new ReceivedBudgetSpaceInvitationResponse(invitation.Id, space.Name, invitation.Role, invitation.ExpiresAtUtc))
            .ToListAsync(token);
    }

    public async Task<BudgetSpaceInvitationAcceptanceResponse> AcceptReceivedAsync(string userId, Guid invitationId,
        CancellationToken token)
    {
        var spaceId = await RecipientInvitations(userId).Where(invitation => invitation.Id == invitationId)
            .Select(invitation => (Guid?)invitation.BudgetSpaceId).SingleOrDefaultAsync(token);
        if (spaceId is not Guid walletId)
            throw new ApiProblemException(404, "BudgetInvitationNotFound");
        return await AcceptInvitationAsync(userId, walletId, invitationId, token);
    }

    private IQueryable<BudgetSpaceInvitation> RecipientInvitations(string userId) =>
        from user in database.Users.AsNoTracking()
        join invitation in database.BudgetSpaceInvitations.AsNoTracking() on user.NormalizedEmail equals invitation.NormalizedEmail
        where user.Id == userId && user.EmailConfirmed
        select invitation;

    public async Task<BudgetSpaceInvitationAcceptanceResponse> AcceptAsync(string userId,
        BudgetSpaceInvitationAcceptanceRequest request, CancellationToken token)
    {
        var rawToken = request.Token;
        if (rawToken is null || rawToken.Length != 64 || !rawToken.All(Uri.IsHexDigit))
            throw new ApiProblemException(400, "BudgetInvitationInvalidToken");

        var hash = Hash(rawToken);
        var invitation = await database.BudgetSpaceInvitations.AsNoTracking()
            .Where(invite => invite.TokenHash == hash)
            .Select(invite => new { invite.Id, invite.BudgetSpaceId })
            .SingleOrDefaultAsync(token);
        if (invitation is null)
            throw new ApiProblemException(404, "BudgetInvitationNotFound");

        return await AcceptInvitationAsync(userId, invitation.BudgetSpaceId, invitation.Id, token);
    }

    private Task<BudgetSpaceInvitationAcceptanceResponse> AcceptInvitationAsync(string userId, Guid spaceId,
        Guid invitationId, CancellationToken token) =>
        MutateAsync(spaceId, async _ =>
        {
            var invitation = await database.BudgetSpaceInvitations.SingleAsync(invite => invite.Id == invitationId, token);
            var recipient = await database.Users.AsNoTracking().Where(user => user.Id == userId)
                .Select(user => new { user.EmailConfirmed, user.NormalizedEmail }).SingleOrDefaultAsync(token);
            if (recipient is null || !recipient.EmailConfirmed ||
                !string.Equals(recipient.NormalizedEmail, invitation.NormalizedEmail, StringComparison.Ordinal))
                throw new ApiProblemException(403, "BudgetInvitationWrongEmail");
            if (invitation.ClosedAtUtc is not null)
                throw new ApiProblemException(410, "BudgetInvitationClosed");
            var acceptedAt = UtcNow;
            if (invitation.ExpiresAtUtc <= acceptedAt)
                throw new ApiProblemException(410, "BudgetInvitationExpired");

            if (!await database.BudgetSpaceMembers.AnyAsync(member =>
                    member.BudgetSpaceId == spaceId && member.UserId == userId, token))
                database.BudgetSpaceMembers.Add(new BudgetSpaceMember
                {
                    BudgetSpaceId = spaceId,
                    UserId = userId,
                    Role = invitation.Role
                });
            invitation.ClosedAtUtc = acceptedAt;
            return new BudgetSpaceInvitationAcceptanceResponse(spaceId);
        }, token);

    public Task ChangeRoleAsync(string userId, Guid spaceId, string memberId, BudgetSpaceRole role,
        CancellationToken token)
    {
        ValidateRole(role);
        return MutateAsync(spaceId, async _ =>
        {
            await RequireOwnerAsync(userId, spaceId, token);
            var member = await GetMemberAsync(spaceId, memberId, token);
            if (role == BudgetSpaceRole.Editor)
                await EnsureAnotherOwnerAsync(member, token);
            member.Role = role;
            return true;
        }, token);
    }

    public Task RemoveMemberAsync(string userId, Guid spaceId, string memberId, CancellationToken token)
        => MutateAsync(spaceId, async _ =>
        {
            await RequireOwnerAsync(userId, spaceId, token);
            await RemoveMembershipAsync(spaceId, memberId, token);
            return true;
        }, token);

    public Task LeaveAsync(string userId, Guid spaceId, CancellationToken token)
        => MutateAsync(spaceId, async _ =>
        {
            await RemoveMembershipAsync(spaceId, userId, token);
            return true;
        }, token);

    private DateTimeOffset UtcNow => clock.GetUtcNow();

    private async Task RequireOwnerAsync(string userId, Guid spaceId, CancellationToken token)
    {
        var role = await database.BudgetSpaceMembers.AsNoTracking()
            .Where(member => member.BudgetSpaceId == spaceId && member.UserId == userId && member.BudgetSpace!.IsActive)
            .Select(member => (BudgetSpaceRole?)member.Role).SingleOrDefaultAsync(token);
        if (role is null)
            throw new ApiProblemException(404, "BudgetSharingNotFound");
        if (role != BudgetSpaceRole.Owner)
            throw new ApiProblemException(403, "BudgetSharingOwnerRequired");
    }

    private Task<bool> EmailBelongsToMemberAsync(Guid spaceId, string normalizedEmail, CancellationToken token)
        => (from member in database.BudgetSpaceMembers
            join user in database.Users on member.UserId equals user.Id
            where member.BudgetSpaceId == spaceId && user.NormalizedEmail == normalizedEmail
            select member).AnyAsync(token);

    private async Task<BudgetSpaceInvitation> GetPendingInvitationAsync(Guid spaceId, Guid id, CancellationToken token)
        => await database.BudgetSpaceInvitations.SingleOrDefaultAsync(invite =>
            invite.Id == id && invite.BudgetSpaceId == spaceId && invite.ClosedAtUtc == null, token)
            ?? throw new ApiProblemException(404, "BudgetInvitationNotFound");

    private async Task<BudgetSpaceMember> GetMemberAsync(Guid spaceId, string userId, CancellationToken token)
        => await database.BudgetSpaceMembers.FindAsync([spaceId, userId], token)
            ?? throw new ApiProblemException(404, "BudgetSharingMemberNotFound");

    private async Task RemoveMembershipAsync(Guid spaceId, string userId, CancellationToken token)
    {
        var member = await GetMemberAsync(spaceId, userId, token);
        await EnsureAnotherOwnerAsync(member, token);
        database.BudgetSpaceMembers.Remove(member);
    }

    private async Task EnsureAnotherOwnerAsync(BudgetSpaceMember member, CancellationToken token)
    {
        if (member.Role == BudgetSpaceRole.Owner && !await database.BudgetSpaceMembers.AnyAsync(other =>
                other.BudgetSpaceId == member.BudgetSpaceId && other.UserId != member.UserId &&
                other.Role == BudgetSpaceRole.Owner, token))
            throw new ApiProblemException(409, "BudgetSharingLastOwner");
    }

    private static void ValidateRole(BudgetSpaceRole role)
    {
        if (role is not (BudgetSpaceRole.Owner or BudgetSpaceRole.Editor))
            throw new ApiProblemException(400, "BudgetSharingInvalidRole");
    }

    private InvitationDelivery CreateInvitation(BudgetSpace space, string email, string normalizedEmail,
        BudgetSpaceRole role)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        database.BudgetSpaceInvitations.Add(new BudgetSpaceInvitation
        {
            BudgetSpaceId = space.Id,
            Email = email,
            NormalizedEmail = normalizedEmail,
            ExpiresAtUtc = UtcNow.Add(InvitationLifetime),
            Role = role,
            TokenHash = Hash(token)
        });
        return new InvitationDelivery(email, space.Name, token);
    }

    private async Task SendAsync(InvitationDelivery delivery, CancellationToken token)
    {
        try
        {
            if (!Uri.TryCreate(mailOptions.Value.FrontendUrl, UriKind.Absolute, out var frontend) ||
                frontend.Scheme is not ("http" or "https"))
                throw new InvalidOperationException("Invalid frontend URL.");
            var link = new Uri(frontend, $"/wallet-invitation#token={delivery.Token}").AbsoluteUri;
            await emailSender.SendBudgetSpaceInvitationAsync(delivery.Email, delivery.SpaceName, link, token);
        }
        catch (Exception exception) when (exception is SmtpException or InvalidOperationException or FormatException)
        {
            logger.LogWarning("Budget space invitation could not be sent ({ExceptionType}).", exception.GetType().Name);
            throw new ApiProblemException(503, "BudgetInvitationSendFailed");
        }
    }

    private async Task<TResult> MutateAsync<TResult>(Guid spaceId, Func<BudgetSpace, Task<TResult>> action,
        CancellationToken token)
    {
        if (database.Database.IsSqlServer())
        {
            await using var transaction = await database.Database.BeginTransactionAsync(token);
            // Every sharing mutation locks the same parent row until commit, including removal by another owner.
            var space = await database.BudgetSpaces
                .FromSqlInterpolated($"SELECT * FROM [BudgetSpaces] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {spaceId}")
                .AsNoTracking().SingleOrDefaultAsync(item => item.IsActive, token);
            var result = await SaveAsync(space);
            await transaction.CommitAsync(token);
            return result;
        }

        // The test-mode in-memory provider has no real transactions or row locks.
        await InMemoryMutationLock.WaitAsync(token);
        try
        {
            var space = await database.BudgetSpaces.AsNoTracking()
                .SingleOrDefaultAsync(item => item.Id == spaceId && item.IsActive, token);
            return await SaveAsync(space);
        }
        finally
        {
            InMemoryMutationLock.Release();
        }

        async Task<TResult> SaveAsync(BudgetSpace? space)
        {
            if (space is null)
                throw new ApiProblemException(404, "BudgetSharingNotFound");
            var result = await action(space);
            await database.SaveChangesAsync(token);
            return result;
        }
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private sealed record InvitationDelivery(string Email, string SpaceName, string Token);
}
