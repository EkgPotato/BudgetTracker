using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text.Json;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Finance.Api.Services;
using Finance.Api.Features.Auth;
using Finance.Infrastructure.Data;
using Finance.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Finance.Tests;

public sealed class ApiContractTests : IClassFixture<ApiContractTests.TestApiFactory>
{
    private const string Password = "IntegrationPass123!";
    private readonly TestApiFactory factory;

    public ApiContractTests(TestApiFactory factory)
    {
        this.factory = factory;
    }

    [Fact]
    public async Task Dashboard_requires_authentication()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/dashboard");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Register_with_missing_credentials_returns_validation_problem()
    {
        using var client = factory.CreateCookieClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new { email = "", password = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Login_denies_user_with_unconfirmed_email()
    {
        var email = $"unconfirmed-{Guid.NewGuid():N}@example.test";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<FinanceUser>>();
            var result = await users.CreateAsync(new FinanceUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = false
            }, "IntegrationPass123!");
            Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(error => error.Description)));
        }

        using var client = factory.CreateCookieClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = "IntegrationPass123!"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Confirmed_user_can_access_protected_endpoint_with_session_cookie()
    {
        var email = $"confirmed-{Guid.NewGuid():N}@example.test";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<FinanceUser>>();
            var result = await users.CreateAsync(new FinanceUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true
            }, "IntegrationPass123!");
            Assert.True(result.Succeeded);
        }

        using var client = factory.CreateCookieClient();
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "IntegrationPass123!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var content = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        Assert.False(content.RootElement.TryGetProperty("accessToken", out _));
        Assert.Equal(email, content.RootElement.GetProperty("email").GetString());
        Assert.Contains(login.Headers.GetValues("Set-Cookie"), value =>
            value.StartsWith("PodliczSession=", StringComparison.Ordinal) &&
            value.Contains("httponly", StringComparison.OrdinalIgnoreCase) &&
            value.Contains("secure", StringComparison.OrdinalIgnoreCase));

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Logout_requires_csrf_and_revokes_the_server_session()
    {
        var email = $"logout-{Guid.NewGuid():N}@example.test";
        await CreateConfirmedUserAsync(factory.Services, email);
        using var signedIn = factory.CreateCookieClient();
        using var login = await signedIn.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var cookie = login.Headers.GetValues("Set-Cookie")
            .Single(value => value.StartsWith("PodliczSession=", StringComparison.Ordinal)).Split(';')[0];

        using var duplicate = factory.CreateDefaultClient(new Uri("https://localhost"));
        duplicate.DefaultRequestHeaders.Add("Cookie", cookie);
        Assert.Equal(HttpStatusCode.BadRequest, (await duplicate.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await duplicate.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await signedIn.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await duplicate.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Password_reset_hides_account_existence_and_unlocks_the_account_without_restoring_old_sessions()
    {
        var email = $"reset-{Guid.NewGuid():N}@example.test";
        using var signedIn = await SignInNewUserAsync(email);
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<FinanceUser>>();
            var account = await users.FindByEmailAsync(email);
            Assert.NotNull(account);
            account.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(15);
            account.AccessFailedCount = 3;
            Assert.True((await users.UpdateAsync(account)).Succeeded);
        }
        using var guest = factory.CreateCookieClient();
        using var known = await guest.PostAsJsonAsync("/api/auth/forgot-password", new { email });
        using var unknown = await guest.PostAsJsonAsync("/api/auth/forgot-password",
            new { email = $"missing-{Guid.NewGuid():N}@example.test" });
        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(known.StatusCode, unknown.StatusCode);
        Assert.Equal(await known.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
        var link = await factory.Email.WaitForResetLink(email);
        Assert.Equal("/reset-password", link.AbsolutePath);
        Assert.Empty(link.Query);
        var fragment = QueryHelpers.ParseQuery(link.Fragment.TrimStart('#'));
        var request = new
        {
            userId = fragment["resetUserId"].ToString(),
            token = fragment["resetToken"].ToString(),
            newPassword = "ChangedPass123!"
        };
        var invalid = new { request.userId, token = "aW52YWxpZA", request.newPassword };
        var linkRequest = new { request.userId, request.token };
        using var linkDetails = await guest.PostAsJsonAsync("/api/auth/reset-password/link", linkRequest);
        Assert.Equal(HttpStatusCode.OK, linkDetails.StatusCode);
        Assert.True(linkDetails.Headers.CacheControl?.NoStore == true);
        var accountHint = await linkDetails.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal($"{email[0]}•••@example.test", accountHint.GetProperty("maskedEmail").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.PostAsJsonAsync("/api/auth/reset-password/link", invalid)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.PostAsJsonAsync("/api/auth/reset-password", invalid)).StatusCode);
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<FinanceUser>>();
            var account = await users.FindByIdAsync(request.userId);
            Assert.NotNull(account);
            Assert.True(await users.IsLockedOutAsync(account));
            Assert.Equal(3, account.AccessFailedCount);
        }
        Assert.Equal(HttpStatusCode.NoContent, (await guest.PostAsJsonAsync("/api/auth/reset-password", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await signedIn.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.PostAsJsonAsync("/api/auth/reset-password", request)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.PostAsJsonAsync("/api/auth/reset-password/link", linkRequest)).StatusCode);
        using (var scope = factory.Services.CreateScope())
        {
            var account = await scope.ServiceProvider.GetRequiredService<UserManager<FinanceUser>>().FindByIdAsync(request.userId);
            Assert.NotNull(account);
            Assert.Null(account.LockoutEnd);
            Assert.Equal(0, account.AccessFailedCount);
        }
        Assert.Equal(HttpStatusCode.OK,
            (await guest.PostAsJsonAsync("/api/auth/login", new { email, password = request.newPassword })).StatusCode);
    }

    [Fact]
    public async Task Server_enforces_the_absolute_browser_session_expiry()
    {
        var email = $"expiry-{Guid.NewGuid():N}@example.test";
        using var signedIn = await SignInNewUserAsync(email);
        using var scope = factory.Services.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<UserManager<FinanceUser>>().FindByEmailAsync(email);
        var database = scope.ServiceProvider.GetRequiredService<FinanceDbContext>();
        var row = database.Set<BrowserSession>().Single(session => session.UserId == user!.Id);
        database.Entry(row).Property(session => session.ExpiresAtUtc).CurrentValue = DateTimeOffset.UtcNow.AddSeconds(-1);
        await database.SaveChangesAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await signedIn.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Password_reset_rejects_an_expired_link()
    {
        using var expiredApp = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.PostConfigure<PasswordResetTokenOptions>(options => options.TokenLifespan = TimeSpan.Zero)));
        var email = $"expired-reset-{Guid.NewGuid():N}@example.test";
        await CreateConfirmedUserAsync(expiredApp.Services, email);
        using var guest = expiredApp.CreateDefaultClient(new Uri("https://localhost"), new CookieAndCsrfHandler());
        Assert.Equal(HttpStatusCode.Accepted,
            (await guest.PostAsJsonAsync("/api/auth/forgot-password", new { email })).StatusCode);
        var link = await factory.Email.WaitForResetLink(email);
        var fragment = QueryHelpers.ParseQuery(link.Fragment.TrimStart('#'));
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.PostAsJsonAsync("/api/auth/reset-password", new
        {
            userId = fragment["resetUserId"].ToString(),
            token = fragment["resetToken"].ToString(),
            newPassword = "ChangedPass123!"
        })).StatusCode);
    }

    [Fact]
    public async Task Email_change_keeps_old_sign_in_until_the_new_address_is_confirmed()
    {
        var oldEmail = $"old-{Guid.NewGuid():N}@example.test";
        var newEmail = $"new+{Guid.NewGuid():N}@example.test";
        using var signedIn = await SignInNewUserAsync(oldEmail);
        using var anonymous = factory.CreateCookieClient();

        using var pending = await signedIn.PutAsJsonAsync("/api/auth/email", new { newEmail, currentPassword = Password });
        Assert.Equal(HttpStatusCode.Accepted, pending.StatusCode);
        var pendingUser = await pending.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(oldEmail, pendingUser.GetProperty("email").GetString());
        var confirmation = factory.Email.TakeChangeLink(newEmail);
        Assert.Empty(confirmation.Query);
        var parameters = QueryHelpers.ParseQuery(confirmation.Fragment.TrimStart('#'));
        Assert.Equal(newEmail, parameters["confirmEmail"].ToString());
        var userId = parameters["confirmUserId"].ToString();
        var token = parameters["confirmToken"].ToString();

        await AssertLoginAsync(anonymous, oldEmail, HttpStatusCode.OK);
        await AssertLoginAsync(anonymous, newEmail, HttpStatusCode.Unauthorized);
        using var tampered = await anonymous.PostAsJsonAsync("/api/auth/confirm-email",
            new { userId, token, newEmail = $"other-{Guid.NewGuid():N}@example.test" });
        Assert.Equal(HttpStatusCode.BadRequest, tampered.StatusCode);

        using var confirmed = await anonymous.PostAsJsonAsync("/api/auth/confirm-email", new { userId, token, newEmail });
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        using var beforeChangeSession = await signedIn.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, beforeChangeSession.StatusCode);
        await AssertLoginAsync(anonymous, oldEmail, HttpStatusCode.Unauthorized);
        await AssertLoginAsync(anonymous, newEmail, HttpStatusCode.OK);
        using var replayed = await anonymous.PostAsJsonAsync("/api/auth/confirm-email", new { userId, token, newEmail });
        Assert.Equal(HttpStatusCode.BadRequest, replayed.StatusCode);

        using var scope = factory.Services.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<UserManager<FinanceUser>>().FindByIdAsync(userId);
        Assert.NotNull(user);
        Assert.Equal(newEmail, user.Email);
        Assert.Equal(newEmail, user.UserName);
        Assert.True(user.EmailConfirmed);
    }

    [Fact]
    public async Task Email_change_delivery_failure_keeps_the_current_address_and_session()
    {
        var oldEmail = $"current-{Guid.NewGuid():N}@example.test";
        var newEmail = $"unreachable-{Guid.NewGuid():N}@example.test";
        using var signedIn = await SignInNewUserAsync(oldEmail);
        using var anonymous = factory.CreateCookieClient();
        factory.Email.FailNextChangeLink(newEmail);

        using var response = await signedIn.PutAsJsonAsync("/api/auth/email", new { newEmail, currentPassword = Password });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var currentUser = await signedIn.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, currentUser.StatusCode);
        var user = await currentUser.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(oldEmail, user.GetProperty("email").GetString());
        await AssertLoginAsync(anonymous, oldEmail, HttpStatusCode.OK);
        await AssertLoginAsync(anonymous, newEmail, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Cancelled_email_change_delivery_keeps_the_current_address_and_session()
    {
        var oldEmail = $"current-{Guid.NewGuid():N}@example.test";
        var newEmail = $"cancelled-{Guid.NewGuid():N}@example.test";
        using var signedIn = await SignInNewUserAsync(oldEmail);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var sending = factory.Email.PauseNextChangeLink(newEmail);

        var pending = signedIn.PutAsJsonAsync("/api/auth/email", new { newEmail, currentPassword = Password }, cancellation.Token);
        await sending.WaitAsync(cancellation.Token);
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await pending);

        var user = await signedIn.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.Equal(oldEmail, user.GetProperty("email").GetString());
    }

    [Fact]
    public async Task Completing_onboarding_persists_the_profile_and_creates_the_account_once()
    {
        using var signedIn = await SignInNewUserAsync($"onboarding-{Guid.NewGuid():N}@example.test");
        var request = new { displayName = "Example", budgetSpaceName = "Household", accountName = "Checking", accountType = "bank", openingBalance = 25m };

        using var completed = await signedIn.PostAsJsonAsync("/api/auth/onboarding", request);
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        using var repeated = await signedIn.PostAsJsonAsync("/api/auth/onboarding", request);
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);

        var user = await signedIn.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.True(user.GetProperty("onboardingCompleted").GetBoolean());
        Assert.Equal("Example", user.GetProperty("displayName").GetString());
        var account = Assert.Single((await signedIn.GetFromJsonAsync<JsonElement>("/api/accounts")).EnumerateArray());
        Assert.Equal(25m, account.GetProperty("balance").GetDecimal());
    }

    private async Task<HttpClient> SignInNewUserAsync(string email)
    {
        await CreateConfirmedUserAsync(factory.Services, email);
        var client = factory.CreateCookieClient();
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return client;
    }

    private static async Task CreateConfirmedUserAsync(IServiceProvider services, string email)
    {
        using var scope = services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<FinanceUser>>();
        var result = await users.CreateAsync(new FinanceUser { UserName = email, Email = email, EmailConfirmed = true }, Password);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(error => error.Description)));
    }

    private static async Task AssertLoginAsync(HttpClient client, string email, HttpStatusCode expected)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        Assert.Equal(expected, response.StatusCode);
    }

    public sealed class TestApiFactory : WebApplicationFactory<Program>
    {
        internal CapturingEmail Email { get; } = new();

        public TestApiFactory()
        {
            Environment.SetEnvironmentVariable("Testing__DemoPassword", "IntegrationPass123!");
        }

        internal HttpClient CreateCookieClient() => CreateDefaultClient(new Uri("https://localhost"), new CookieAndCsrfHandler());

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(Email);
            });
        }
    }

    internal sealed class CapturingEmail : IEmailSender
    {
        public Task SendReminderAsync(string recipient, string name, DateOnly dueOn, string language, string link,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        private readonly ConcurrentDictionary<string, Uri> changeLinks = new();
        private readonly ConcurrentDictionary<string, TaskCompletionSource<Uri>> resetLinks = new();
        private readonly ConcurrentDictionary<string, byte> failedRecipients = new();
        private readonly ConcurrentDictionary<string, TaskCompletionSource> pausedRecipients = new();

        public void FailNextChangeLink(string recipient) => failedRecipients[recipient] = 0;

        public Task PauseNextChangeLink(string recipient)
        {
            var sending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            pausedRecipients[recipient] = sending;
            return sending.Task;
        }

        public Uri TakeChangeLink(string recipient) => changeLinks.TryRemove(recipient, out var link)
            ? link : throw new InvalidOperationException("No email change confirmation was sent.");

        public async Task SendEmailChangeConfirmationAsync(string recipient, string link, CancellationToken cancellationToken)
        {
            if (failedRecipients.TryRemove(recipient, out _)) throw new SmtpException("Delivery failed in the test fixture.");
            if (pausedRecipients.TryRemove(recipient, out var sending))
            {
                sending.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            changeLinks[recipient] = new Uri(link);
        }

        public Task SendConfirmationAsync(string recipient, string link, CancellationToken cancellationToken)
            => throw new NotSupportedException("This fixture does not test sending registration confirmation emails.");

        public Task SendBudgetSpaceInvitationAsync(string recipient, string budgetSpaceName, string link, CancellationToken cancellationToken)
            => throw new NotSupportedException("This fixture does not test wallet invitations.");

        public Task<Uri> WaitForResetLink(string recipient) => ResetLink(recipient).Task.WaitAsync(TimeSpan.FromSeconds(10));

        public Task SendPasswordResetAsync(string recipient, string link, CancellationToken cancellationToken)
        {
            ResetLink(recipient).TrySetResult(new Uri(link));
            return Task.CompletedTask;
        }

        private TaskCompletionSource<Uri> ResetLink(string recipient) =>
            resetLinks.GetOrAdd(recipient, _ => new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously));
    }
}
