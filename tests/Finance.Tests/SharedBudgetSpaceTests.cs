using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Finance.Api.Services;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Infrastructure.Data;
using Finance.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Finance.Tests;

public sealed class SharedBudgetSpaceTests(SharedBudgetSpaceTests.TestFactory factory) :
    IClassFixture<SharedBudgetSpaceTests.TestFactory>
{
    private const string Password = "IntegrationPass123!";
    private const string Date = "2026-11-15";

    [Fact]
    public async Task Transfers_update_both_wallets_without_exposing_the_private_account()
    {
        using var owner = (await SignInAsync()).Client;
        var editor = await SignInAsync();
        using var editorClient = editor.Client;
        using var outsider = (await SignInAsync()).Client;
        var home = await CreateSpaceAsync(owner, "Home");
        var personal = await CreateSpaceAsync(editorClient, "Private wallet");
        var sharedAccount = await CreateAccountAsync(owner, home, "Household", 0m);
        var privateAccount = await CreateAccountAsync(editorClient, personal, "Private account", 100m);
        await AcceptAsync(editorClient, await InviteAsync(owner, home, editor.Email, "editor"));

        var spaces = await ReadAsync(await editorClient.GetAsync("/api/budget-spaces"), HttpStatusCode.OK);
        Assert.Equal("editor", spaces.EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == home)
            .GetProperty("role").GetString());
        var legacyAccounts = await ReadAsync(await editorClient.GetAsync("/api/accounts"), HttpStatusCode.OK);
        Assert.Single(legacyAccounts.EnumerateArray());
        Assert.Equal(privateAccount, legacyAccounts[0].GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/dashboard?budgetSpaceId={home}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/accounts?budgetSpaceId={personal}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await editorClient.PostAsJsonAsync("/api/accounts",
            new { budgetSpaceId = home, name = "Unauthorized configuration", type = "bank" })).StatusCode);
        var available = await ReadAsync(await editorClient.GetAsync("/api/transfer-accounts"), HttpStatusCode.OK);
        Assert.Contains(available.EnumerateArray(), item => item.GetProperty("id").GetGuid() == privateAccount);
        Assert.Contains(available.EnumerateArray(), item => item.GetProperty("id").GetGuid() == sharedAccount);

        await AssertStatusAsync(owner.PostAsJsonAsync("/api/transfers",
            Transfer(sharedAccount, privateAccount, 10m, "Unauthorized")), HttpStatusCode.NotFound);
        await AssertStatusAsync(editorClient.PostAsJsonAsync("/api/transfers",
            Transfer(privateAccount, sharedAccount, 35m, "Groceries contribution")), HttpStatusCode.Created);
        await AssertStatusAsync(editorClient.PostAsJsonAsync("/api/transfers",
            Transfer(sharedAccount, privateAccount, 5m, null)), HttpStatusCode.Created);

        var homeBalance = await ReadAsync(await owner.GetAsync($"/api/accounts?budgetSpaceId={home}"), HttpStatusCode.OK);
        var personalBalance = await ReadAsync(await editorClient.GetAsync($"/api/accounts?budgetSpaceId={personal}"), HttpStatusCode.OK);
        Assert.Equal(30m, homeBalance[0].GetProperty("balance").GetDecimal());
        Assert.Equal(70m, personalBalance[0].GetProperty("balance").GetDecimal());

        await SeedHistoricalTransferAsync(privateAccount, sharedAccount);
        var rows = await ReadAsync(await owner.GetAsync($"/api/transactions/page?budgetSpaceId={home}"), HttpStatusCode.OK);
        var history = rows.GetProperty("items");
        Assert.Equal(3, history.GetArrayLength());
        Assert.Contains(history.EnumerateArray(), item => item.GetProperty("description").GetString() == "Groceries contribution");
        Assert.DoesNotContain("Historical private note", history.GetRawText());
        Assert.DoesNotContain(privateAccount.ToString(), history.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Private account", history.GetRawText(), StringComparison.OrdinalIgnoreCase);
        var editorRows = await ReadAsync(await editorClient.GetAsync($"/api/transactions?budgetSpaceId={home}"), HttpStatusCode.OK);
        Assert.Contains(editorRows.EnumerateArray(), item => item.GetProperty("description").GetString() == "Historical private note");

        var dashboard = await ReadAsync(await owner.GetAsync($"/api/dashboard?budgetSpaceId={home}"), HttpStatusCode.OK);
        Assert.DoesNotContain("Historical private note", dashboard.GetRawText());
        var report = await ReadAsync(await owner.GetAsync($"/api/reports?from={Date}&to={Date}&budgetSpaceId={home}"), HttpStatusCode.OK);
        Assert.Equal(0m, report.GetProperty("income").GetDecimal());
        Assert.Equal(0m, report.GetProperty("expenses").GetDecimal());
    }

    [Fact]
    public async Task Editors_can_update_shared_entries_but_a_stale_version_cannot_overwrite_them()
    {
        using var owner = (await SignInAsync()).Client;
        var editor = await SignInAsync();
        using var editorClient = editor.Client;
        var home = await CreateSpaceAsync(owner, "Home");
        var accountId = await CreateAccountAsync(owner, home, "Household", 0m);
        var category = await ReadAsync(await owner.PostAsJsonAsync("/api/categories",
            new { budgetSpaceId = home, name = "Food", appliesTo = "expense", sortOrder = 1 }), HttpStatusCode.Created);
        var categoryId = category.GetProperty("id").GetGuid();
        await AcceptAsync(editorClient, await InviteAsync(owner, home, editor.Email, "editor"));

        object Entry(decimal amount, Guid? version = null) =>
            new { accountId, categoryId, kind = "expense", amount, occurredOn = Date, description = "Groceries", version };

        var created = await ReadAsync(await owner.PostAsJsonAsync("/api/transactions", Entry(10m)), HttpStatusCode.Created);
        var id = created.GetProperty("id").GetGuid();
        var url = $"/api/transactions/{id}";
        var version = created.GetProperty("version").GetGuid();
        var updated = await ReadAsync(await editorClient.PutAsJsonAsync(url, Entry(20m, version)), HttpStatusCode.OK);
        var newVersion = updated.GetProperty("version").GetGuid();
        Assert.NotEqual(version, newVersion);
        await AssertStatusAsync(owner.PutAsJsonAsync(url, Entry(40m, version)), HttpStatusCode.Conflict);
        await AssertStatusAsync(owner.DeleteAsync($"{url}?version={version}"), HttpStatusCode.Conflict);
        await AssertStatusAsync(editorClient.DeleteAsync($"{url}?version={newVersion}"), HttpStatusCode.NoContent);

        await Task.WhenAll(
            AssertStatusAsync(owner.PostAsJsonAsync("/api/transactions", Entry(14m)), HttpStatusCode.Created),
            AssertStatusAsync(editorClient.PostAsJsonAsync("/api/transactions", Entry(16m)), HttpStatusCode.Created));
        var sharedRows = await ReadAsync(await editorClient.GetAsync($"/api/transactions?budgetSpaceId={home}"), HttpStatusCode.OK);
        Assert.Equal(2, sharedRows.GetArrayLength());
    }

    [Fact]
    public async Task Invitations_preserve_email_role_and_the_last_owner()
    {
        var owner = await SignInAsync();
        using var ownerClient = owner.Client;
        var guest = await SignInAsync();
        using var guestClient = guest.Client;
        using var wrongClient = (await SignInAsync()).Client;
        var space = await CreateSpaceAsync(ownerClient, "Home");
        var sharing = $"/api/budget-spaces/{space}";
        var oldToken = await InviteAsync(ownerClient, space, guest.Email, "editor");
        var details = await ReadAsync(await ownerClient.GetAsync($"{sharing}/sharing"), HttpStatusCode.OK);
        var invitation = details.GetProperty("invitations")[0].GetProperty("id").GetGuid();
        await AssertStatusAsync(ownerClient.PostAsync($"{sharing}/invitations/{invitation}/resend", null), HttpStatusCode.NoContent);
        var token = factory.Email.TakeToken(guest.Email);
        Assert.NotEqual(oldToken, token);
        Assert.False((await AcceptResponseAsync(guestClient, oldToken)).IsSuccessStatusCode);
        Assert.False((await AcceptResponseAsync(wrongClient, token)).IsSuccessStatusCode);

        var attempts = await Task.WhenAll(AcceptResponseAsync(guestClient, token), AcceptResponseAsync(guestClient, token));
        Assert.Single(attempts, response => response.IsSuccessStatusCode);
        foreach (var response in attempts) response.Dispose();
        await AssertStatusAsync(guestClient.GetAsync($"{sharing}/sharing"), HttpStatusCode.Forbidden);
        await AssertStatusAsync(ownerClient.DeleteAsync($"{sharing}/membership"), HttpStatusCode.Conflict);

        details = await ReadAsync(await ownerClient.GetAsync($"{sharing}/sharing"), HttpStatusCode.OK);
        var guestId = details.GetProperty("members").EnumerateArray().Single(member =>
            member.GetProperty("role").GetString() == "editor").GetProperty("userId").GetString();
        await AssertStatusAsync(ownerClient.PutAsJsonAsync($"{sharing}/members/{guestId}", new { role = "owner" }), HttpStatusCode.NoContent);
        Assert.Equal(HttpStatusCode.OK, (await guestClient.GetAsync($"{sharing}/sharing")).StatusCode);

        var leaves = await Task.WhenAll(ownerClient.DeleteAsync($"{sharing}/membership"), guestClient.DeleteAsync($"{sharing}/membership"));
        Assert.Single(leaves, response => response.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(leaves, response => response.StatusCode == HttpStatusCode.Conflict);
        var departedClient = leaves[0].StatusCode == HttpStatusCode.NoContent ? ownerClient : guestClient;
        foreach (var response in leaves) response.Dispose();
        await AssertStatusAsync(departedClient.GetAsync($"/api/transactions?budgetSpaceId={space}"), HttpStatusCode.NotFound);
    }

    private async Task<(HttpClient Client, string Email)> SignInAsync()
    {
        var email = $"sharing-{Guid.NewGuid():N}@example.test";
        using (var scope = factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<FinanceUser>>();
            var result = await userManager.CreateAsync(new FinanceUser
            {
                UserName = email, Email = email, EmailConfirmed = true, DisplayName = "Sharing test", OnboardingCompleted = true
            }, Password);
            Assert.True(result.Succeeded);
        }
        var client = factory.CreateCookieClient();
        await SignInClientAsync(client, email);
        return (client, email);
    }

    [Fact]
    public async Task A_new_user_can_register_confirm_their_email_and_join_after_onboarding()
    {
        using var owner = (await SignInAsync()).Client;
        using var guest = factory.CreateCookieClient();
        var email = $"new-{Guid.NewGuid():N}@example.test";
        var space = await CreateSpaceAsync(owner, "Home");
        var token = await InviteAsync(owner, space, email, "editor");

        await AssertStatusAsync(guest.PostAsJsonAsync("/api/auth/register", new { email, password = Password }), HttpStatusCode.Accepted);
        var confirmation = factory.Email.TakeConfirmation(email);
        await AssertStatusAsync(guest.PostAsJsonAsync("/api/auth/confirm-email",
            new { userId = confirmation.UserId, token = confirmation.Token }), HttpStatusCode.OK);
        await SignInClientAsync(guest, email);
        await AssertStatusAsync(guest.PostAsJsonAsync("/api/auth/onboarding", new
        {
            displayName = "New person", budgetSpaceName = "Private wallet", accountName = "Private account",
            accountType = "bank", openingBalance = 0
        }), HttpStatusCode.OK);
        await AcceptAsync(guest, token);

        var spaces = await ReadAsync(await guest.GetAsync("/api/budget-spaces"), HttpStatusCode.OK);
        Assert.Equal(2, spaces.GetArrayLength());
        Assert.Contains(spaces.EnumerateArray(), item => item.GetProperty("role").GetString() == "owner");
        Assert.Contains(spaces.EnumerateArray(), item => item.GetProperty("id").GetGuid() == space &&
            item.GetProperty("role").GetString() == "editor");
    }

    [Fact]
    public async Task Only_the_confirmed_recipient_can_find_and_accept_an_invitation_in_the_app()
    {
        using var owner = (await SignInAsync()).Client;
        using var stranger = (await SignInAsync()).Client;
        var guest = await SignInAsync();
        using var recipient = guest.Client;
        var space = await CreateSpaceAsync(owner, "Shared household");
        var emailToken = await InviteAsync(owner, space, guest.Email, "editor");
        const string inbox = "/api/budget-spaces/invitations";

        var invitations = await ReadAsync(await recipient.GetAsync(inbox), HttpStatusCode.OK);
        var invitation = Assert.Single(invitations.EnumerateArray());
        Assert.Equal("Shared household", invitation.GetProperty("budgetSpaceName").GetString());
        Assert.Equal("editor", invitation.GetProperty("role").GetString());
        Assert.True(invitation.GetProperty("expiresAtUtc").GetDateTimeOffset() > DateTimeOffset.UtcNow);
        Assert.False(invitation.TryGetProperty("token", out _));
        var acceptPath = $"{inbox}/{invitation.GetProperty("id").GetGuid()}/accept";
        Assert.Empty((await ReadAsync(await stranger.GetAsync(inbox), HttpStatusCode.OK)).EnumerateArray());
        await AssertStatusAsync(stranger.PostAsync(acceptPath, null), HttpStatusCode.NotFound);

        var accepted = await ReadAsync(await recipient.PostAsync(acceptPath, null), HttpStatusCode.OK);
        Assert.Equal(space, accepted.GetProperty("budgetSpaceId").GetGuid());
        Assert.Empty((await ReadAsync(await recipient.GetAsync(inbox), HttpStatusCode.OK)).EnumerateArray());
        await AssertStatusAsync(recipient.PostAsync(acceptPath, null), HttpStatusCode.Gone);
        await AssertStatusAsync(AcceptResponseAsync(recipient, emailToken), HttpStatusCode.Gone);
    }

    [Fact]
    public async Task Expired_and_cancelled_invitations_do_not_grant_access()
    {
        using var owner = (await SignInAsync()).Client;
        var guest = await SignInAsync();
        using var guestClient = guest.Client;
        var space = await CreateSpaceAsync(owner, "Home");
        var token = await InviteAsync(owner, space, guest.Email, "owner");
        var sharing = $"/api/budget-spaces/{space}";
        var details = await ReadAsync(await owner.GetAsync($"{sharing}/sharing"), HttpStatusCode.OK);
        var invitationId = details.GetProperty("invitations")[0].GetProperty("id").GetGuid();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<FinanceDbContext>();
            var invitation = (await database.BudgetSpaceInvitations.FindAsync(invitationId))!;
            invitation.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
            await database.SaveChangesAsync();
        }

        await AssertStatusAsync(AcceptResponseAsync(guestClient, token), HttpStatusCode.Gone);
        const string inbox = "/api/budget-spaces/invitations";
        Assert.Empty((await ReadAsync(await guestClient.GetAsync(inbox), HttpStatusCode.OK)).EnumerateArray());
        await AssertStatusAsync(guestClient.PostAsync($"{inbox}/{invitationId}/accept", null), HttpStatusCode.Gone);
        await AssertStatusAsync(owner.PostAsync($"{sharing}/invitations/{invitationId}/resend", null), HttpStatusCode.NoContent);
        var renewedToken = factory.Email.TakeToken(guest.Email);
        details = await ReadAsync(await owner.GetAsync($"{sharing}/sharing"), HttpStatusCode.OK);
        invitationId = details.GetProperty("invitations")[0].GetProperty("id").GetGuid();
        await AssertStatusAsync(owner.DeleteAsync($"{sharing}/invitations/{invitationId}"), HttpStatusCode.NoContent);
        await AssertStatusAsync(AcceptResponseAsync(guestClient, renewedToken), HttpStatusCode.Gone);
        Assert.Empty((await ReadAsync(await guestClient.GetAsync(inbox), HttpStatusCode.OK)).EnumerateArray());
        await AssertStatusAsync(guestClient.PostAsync($"{inbox}/{invitationId}/accept", null), HttpStatusCode.Gone);
        await AssertStatusAsync(guestClient.GetAsync($"/api/accounts?budgetSpaceId={space}"), HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Changing_category_type_preserves_existing_links(bool withTransaction)
    {
        using var owner = (await SignInAsync()).Client;
        var space = await CreateSpaceAsync(owner, "Home");
        var category = await CreateCategoryAsync(owner, space, "Travel", "expense");

        if (withTransaction)
        {
            var accountId = await CreateAccountAsync(owner, space, "Main", 0m);
            await AssertStatusAsync(owner.PostAsJsonAsync("/api/transactions", new
            {
                accountId, categoryId = category, kind = "expense", amount = 25m, occurredOn = Date
            }), HttpStatusCode.Created);
        }
        else
        {
            await CreateCategoryAsync(owner, space, "Tickets", "expense", category);
        }

        var problem = await ReadAsync(await owner.PutAsJsonAsync($"/api/categories/{category}",
            new { budgetSpaceId = space, name = "Travel", appliesTo = "income" }), HttpStatusCode.Conflict);
        Assert.Equal("CategoryTypeConflict", problem.GetProperty("code").GetString());

        var categories = await ReadAsync(await owner.GetAsync($"/api/categories?budgetSpaceId={space}"), HttpStatusCode.OK);
        Assert.Equal("expense", categories.EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == category)
            .GetProperty("appliesTo").GetString());
    }

    [Fact]
    public async Task Category_names_are_unique_within_their_scope()
    {
        using var owner = (await SignInAsync()).Client;
        var space = await CreateSpaceAsync(owner, "Home");
        var travel = await CreateCategoryAsync(owner, space, "Travel", "expense");
        var other = await CreateCategoryAsync(owner, space, "Other", "expense");
        await CreateCategoryAsync(owner, space, "Travel", "income");

        var rootConflict = await ReadAsync(await owner.PostAsJsonAsync("/api/categories",
            new { budgetSpaceId = space, name = " Travel ", appliesTo = "expense" }), HttpStatusCode.Conflict);
        Assert.Equal("CategoryNameAlreadyExists", rootConflict.GetProperty("code").GetString());

        await CreateCategoryAsync(owner, space, "Tickets", "expense", travel);
        var otherChild = await CreateCategoryAsync(owner, space, "Tickets", "expense", other);
        var siblingConflict = await ReadAsync(await owner.PutAsJsonAsync($"/api/categories/{otherChild}", new
        {
            budgetSpaceId = space, name = "Tickets", appliesTo = "expense", parentCategoryId = travel
        }), HttpStatusCode.Conflict);
        Assert.Equal("CategoryNameAlreadyExists", siblingConflict.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Duplicate_account_create_and_rename_return_conflict()
    {
        using var owner = (await SignInAsync()).Client;
        var space = await CreateSpaceAsync(owner, "Home");
        var candidate = new { budgetSpaceId = space, name = "Main", type = "bank" };

        var outcomes = await Task.WhenAll(owner.PostAsJsonAsync("/api/accounts", candidate),
            owner.PostAsJsonAsync("/api/accounts", candidate));
        using var created = Assert.Single(outcomes, response => response.StatusCode == HttpStatusCode.Created);
        var createConflict = await ReadAsync(Assert.Single(outcomes, response => response.StatusCode != HttpStatusCode.Created),
            HttpStatusCode.Conflict);
        Assert.Equal("AccountNameAlreadyExists", createConflict.GetProperty("code").GetString());

        var secondary = await CreateAccountAsync(owner, space, "Secondary", 0m);
        var renameConflict = await ReadAsync(await owner.PutAsJsonAsync($"/api/accounts/{secondary}", candidate),
            HttpStatusCode.Conflict);
        Assert.Equal("AccountNameAlreadyExists", renameConflict.GetProperty("code").GetString());
    }

    private static async Task<Guid> CreateCategoryAsync(HttpClient client, Guid budgetSpaceId, string name, string appliesTo,
        Guid? parentCategoryId = null) =>
        (await ReadAsync(await client.PostAsJsonAsync("/api/categories", new { budgetSpaceId, name, appliesTo, parentCategoryId }),
            HttpStatusCode.Created)).GetProperty("id").GetGuid();

    private static async Task SignInClientAsync(HttpClient client, string email)
    {
        await ReadAsync(await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }), HttpStatusCode.OK);
    }

    private async Task<string> InviteAsync(HttpClient owner, Guid space, string email, string role)
    {
        await AssertStatusAsync(owner.PostAsJsonAsync($"/api/budget-spaces/{space}/invitations", new { email, role }), HttpStatusCode.NoContent);
        return factory.Email.TakeToken(email);
    }

    private static async Task AcceptAsync(HttpClient client, string token) =>
        await AssertStatusAsync(AcceptResponseAsync(client, token), HttpStatusCode.OK);

    private static Task<HttpResponseMessage> AcceptResponseAsync(HttpClient client, string token) =>
        client.PostAsJsonAsync("/api/budget-spaces/invitations/accept", new { token });

    private static async Task<Guid> CreateSpaceAsync(HttpClient client, string name)
    {
        var space = await ReadAsync(await client.PostAsJsonAsync("/api/budget-spaces", new { name }), HttpStatusCode.Created);
        Assert.Equal("owner", space.GetProperty("role").GetString());
        var id = space.GetProperty("id").GetGuid();
        var details = await ReadAsync(await client.GetAsync($"/api/budget-spaces/{id}/sharing"), HttpStatusCode.OK);
        var member = Assert.Single(details.GetProperty("members").EnumerateArray());
        Assert.Equal("owner", member.GetProperty("role").GetString());
        return id;
    }

    private static async Task<Guid> CreateAccountAsync(HttpClient client, Guid budgetSpaceId, string name, decimal openingBalance) =>
        (await ReadAsync(await client.PostAsJsonAsync("/api/accounts", new
        {
            budgetSpaceId, name, type = "bank", openingBalance, openingBalanceDate = Date
        }), HttpStatusCode.Created)).GetProperty("id").GetGuid();

    private static object Transfer(Guid sourceAccountId, Guid destinationAccountId, decimal amount, string? description) =>
        new { sourceAccountId, destinationAccountId, amount, occurredOn = Date, description, shareNote = true };

    private async Task SeedHistoricalTransferAsync(Guid sourceAccountId, Guid destinationAccountId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<FinanceDbContext>();
        var date = DateOnly.ParseExact(Date, "yyyy-MM-dd");
        const string note = "Historical private note";
        var transfer = new Transfer
        {
            SourceAccountId = sourceAccountId, DestinationAccountId = destinationAccountId,
            Amount = 1m, OccurredOn = date, Description = note
        };
        database.Transfers.Add(transfer);
        database.Transactions.AddRange(
            new FinancialTransaction { AccountId = sourceAccountId, Transfer = transfer, Kind = TransactionKind.TransferDebit, Amount = 1m, OccurredOn = date, Description = note },
            new FinancialTransaction { AccountId = destinationAccountId, Transfer = transfer, Kind = TransactionKind.TransferCredit, Amount = 1m, OccurredOn = date, Description = note });
        await database.SaveChangesAsync();
    }

    private static async Task AssertStatusAsync(Task<HttpResponseMessage> result, HttpStatusCode expected)
    {
        using var response = await result;
        Assert.Equal(expected, response.StatusCode);
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        using (response)
        {
            Assert.Equal(expected, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.Clone();
        }
    }

    public sealed class TestFactory : WebApplicationFactory<Program>
    {
        private readonly bool useSql;
        internal CapturingEmail Email { get; } = new();

        public TestFactory()
        {
            Environment.SetEnvironmentVariable("Testing__DemoPassword", Password);
            var sql = Environment.GetEnvironmentVariable("FINANCE_SHARING_TEST_SQL");
            if (sql is not null && !new SqlConnectionStringBuilder(sql).InitialCatalog.StartsWith(
                    "Finance_Sharing_Verification", StringComparison.Ordinal))
                throw new InvalidOperationException("Use a dedicated Finance_Sharing_Verification database for SQL tests.");
            useSql = sql is not null;
            if (useSql) Environment.SetEnvironmentVariable("ConnectionStrings__FinanceDb", sql);
        }

        internal HttpClient CreateCookieClient() => CreateDefaultClient(new Uri("https://localhost"), new CookieAndCsrfHandler());

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(useSql ? "Development" : "Testing");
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

        private readonly ConcurrentDictionary<string, string> tokens = new();
        private readonly ConcurrentDictionary<string, (string UserId, string Token)> confirmations = new();

        public Task SendConfirmationAsync(string recipient, string link, CancellationToken cancellationToken)
        {
            var uri = new Uri(link);
            Assert.Empty(uri.Query);
            var query = QueryHelpers.ParseQuery(uri.Fragment.TrimStart('#'));
            confirmations[recipient] = (query["confirmUserId"].ToString(), query["confirmToken"].ToString());
            return Task.CompletedTask;
        }

        public Task SendEmailChangeConfirmationAsync(string recipient, string link, CancellationToken cancellationToken)
            => throw new NotSupportedException("This fixture does not test email changes.");

        public Task SendPasswordResetAsync(string recipient, string link, CancellationToken cancellationToken)
            => throw new NotSupportedException("This fixture does not test password reset.");

        public Task SendBudgetSpaceInvitationAsync(string recipient, string budgetSpaceName, string link, CancellationToken cancellationToken)
        {
            tokens[recipient] = QueryHelpers.ParseQuery(new Uri(link).Fragment.TrimStart('#'))["token"].ToString();
            return Task.CompletedTask;
        }

        public string TakeToken(string recipient) =>
            tokens.TryRemove(recipient, out var value) ? value : throw new InvalidOperationException("No invitation sent.");

        public (string UserId, string Token) TakeConfirmation(string recipient) =>
            confirmations.TryRemove(recipient, out var value) ? value : throw new InvalidOperationException("No confirmation sent.");
    }
}
