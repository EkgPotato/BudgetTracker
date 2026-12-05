using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Finance.Infrastructure.Data;
using Finance.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace Finance.Api.Features.Auth;

public sealed class BrowserSessions(FinanceDbContext database, TimeProvider time)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private const string SessionClaim = "podlicz_session";

    public async Task SignInAsync(HttpContext context, FinanceUser user, CancellationToken token)
    {
        var now = time.GetUtcNow();
        var expiresAt = now.Add(Lifetime);
        var sessionId = RandomNumberGenerator.GetHexString(64);
        var sessions = database.Set<BrowserSession>();
        await RemoveAsync(context.User, token);
        if (database.Database.IsRelational())
            await sessions.Where(session => session.ExpiresAtUtc <= now).ExecuteDeleteAsync(token);
        sessions.Add(new BrowserSession { KeyHash = Hash(sessionId), UserId = user.Id, ExpiresAtUtc = expiresAt });
        await database.SaveChangesAsync(token);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.SerialNumber, user.SecurityStamp ?? string.Empty),
            new(SessionClaim, sessionId)
        };
        if (user.IsAdmin) claims.Add(new Claim(ClaimTypes.Role, "Admin"));
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity),
            new AuthenticationProperties { IssuedUtc = now, ExpiresUtc = expiresAt, IsPersistent = true });
    }

    public async Task SignOutAsync(HttpContext context, CancellationToken token)
    {
        await RemoveAsync(context.User, token);
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }

    public async Task<bool> IsValidAsync(ClaimsPrincipal? user, CancellationToken token)
    {
        var userId = user?.FindFirstValue(ClaimTypes.NameIdentifier);
        var sessionId = user?.FindFirstValue(SessionClaim);
        var stamp = user?.FindFirstValue(ClaimTypes.SerialNumber);
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(sessionId) || string.IsNullOrEmpty(stamp))
            return false;

        var hash = Hash(sessionId);
        var now = time.GetUtcNow();
        var currentStamp = await (from session in database.Set<BrowserSession>()
            join account in database.Users on session.UserId equals account.Id
            where session.KeyHash == hash && account.Id == userId && account.EmailConfirmed && session.ExpiresAtUtc > now
            select account.SecurityStamp).SingleOrDefaultAsync(token);
        return string.Equals(currentStamp, stamp, StringComparison.Ordinal);
    }

    private async Task RemoveAsync(ClaimsPrincipal user, CancellationToken token)
    {
        var sessionId = user.FindFirstValue(SessionClaim);
        if (string.IsNullOrEmpty(sessionId)) return;
        var hash = Hash(sessionId);
        var sessions = database.Set<BrowserSession>().Where(session => session.KeyHash == hash);
        if (database.Database.IsRelational())
        {
            await sessions.ExecuteDeleteAsync(token);
            return;
        }

        var existing = await sessions.SingleOrDefaultAsync(token);
        if (existing is null) return;
        database.Remove(existing);
        try { await database.SaveChangesAsync(token); }
        catch (DbUpdateConcurrencyException) { database.Entry(existing).State = EntityState.Detached; }
    }

    private static string Hash(string id) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id)));
}
