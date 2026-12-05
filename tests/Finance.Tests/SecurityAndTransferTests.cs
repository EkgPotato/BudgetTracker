using System;
using System.Linq;
using System.Net;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Finance.Api.Features.Transfers;
using Finance.Api.Features.Auth;
using Finance.Api.Features.Auth.Contracts;
using Finance.Api.Features.Transactions;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Infrastructure.Data;
using Finance.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Finance.Tests;

public sealed class SecurityAndTransferTests : IClassFixture<ApiContractTests.TestApiFactory>
{
    private readonly ApiContractTests.TestApiFactory factory;
    public SecurityAndTransferTests(ApiContractTests.TestApiFactory factory) => this.factory = factory;

    [Fact]
    public async Task Repeated_bad_passwords_lock_the_account()
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<FinanceUser>>();
        var manager = scope.ServiceProvider.GetRequiredService<IAuthManager>();
        var email = $"locked-{Guid.NewGuid():N}@example.test";
        var user = new FinanceUser { UserName = email, Email = email, EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user, "CorrectPass123!")).Succeeded);

        for (var attempt = 0; attempt < 5; attempt++)
            Assert.Null(await manager.LoginAsync(new LoginRequest(email, "WrongPass123!")));

        Assert.True(await users.IsLockedOutAsync(user));
        Assert.Null(await manager.LoginAsync(new LoginRequest(email, "CorrectPass123!")));
    }

    [Fact]
    public async Task Login_endpoint_limits_repeated_requests()
    {
        using var client = factory.CreateCookieClient();
        System.Net.Http.HttpResponseMessage? response = null;
        for (var attempt = 0; attempt < 21; attempt++)
        {
            response?.Dispose();
            response = await client.PostAsJsonAsync("/api/auth/login", new { email = "missing@example.test", password = "WrongPass123!" });
        }
        using (response) Assert.Equal(HttpStatusCode.TooManyRequests, response!.StatusCode);
    }

    [Fact]
    public async Task Onboarding_works_with_the_in_memory_test_database()
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<FinanceUser>>();
        var onboarding = scope.ServiceProvider.GetRequiredService<IOnboardingService>();
        var email = $"onboarding-{Guid.NewGuid():N}@example.test";
        var user = new FinanceUser { UserName = email, Email = email };
        Assert.True((await users.CreateAsync(user, "CorrectPass123!")).Succeeded);
        await onboarding.CompleteAsync(user, new CompleteOnboardingRequest("Name", "Budget", "Account", AccountType.Bank, 10m), CancellationToken.None);
        Assert.True(user.OnboardingCompleted);
        var database = scope.ServiceProvider.GetRequiredService<FinanceDbContext>();
        Assert.Single(database.Accounts.Where(account => account.BudgetSpace!.OwnerId == user.Id));
        Assert.Single(database.BudgetSpaceMembers.Where(member => member.UserId == user.Id && member.Role == BudgetSpaceRole.Owner));
    }

    [Fact]
    public async Task Transfer_entries_are_visible_only_to_their_owner()
    {
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<FinanceDbContext>();
        var transfers = scope.ServiceProvider.GetRequiredService<TransfersService>();
        var transactions = scope.ServiceProvider.GetRequiredService<TransactionsService>();
        var owner = Guid.NewGuid().ToString();
        var outsider = Guid.NewGuid().ToString();
        var budget = BudgetSpaceFixture.Create(owner, "Budget");
        var source = new Account { BudgetSpace = budget, Name = "Source", Type = AccountType.Bank };
        var destination = new Account { BudgetSpace = budget, Name = "Destination", Type = AccountType.Bank };
        database.Accounts.AddRange(source, destination);
        await database.SaveChangesAsync();

        var request = new TransferRequest(source.Id, destination.Id, 12.34m, new DateOnly(2026, 1, 1), "Transfer");
        Assert.Null(await transfers.CreateTransferAsync(outsider, request, CancellationToken.None));
        Assert.NotNull(await transfers.CreateTransferAsync(owner, request, CancellationToken.None));

        var ownerRows = await transactions.GetTransactionResponsesAsync(owner, null, null, CancellationToken.None);
        Assert.Equal(2, ownerRows.Count);
        Assert.Contains(ownerRows, row => row.Kind == TransactionKind.TransferDebit && row.Amount == 12.34m);
        Assert.Contains(ownerRows, row => row.Kind == TransactionKind.TransferCredit && row.Amount == 12.34m);
        Assert.Empty(await transactions.GetTransactionResponsesAsync(outsider, null, null, CancellationToken.None));
    }

    [Fact]
    public async Task Either_transfer_row_copies_the_same_direction_and_losing_either_wallet_blocks_copying()
    {
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<FinanceDbContext>();
        var transfers = scope.ServiceProvider.GetRequiredService<TransfersService>();
        var transactions = scope.ServiceProvider.GetRequiredService<TransactionsService>();
        var user = Guid.NewGuid().ToString();
        var sendingWallet = BudgetSpaceFixture.Create(user, "Sending");
        var receivingWallet = BudgetSpaceFixture.Create(Guid.NewGuid().ToString(), "Receiving");
        var editor = new BudgetSpaceMember { BudgetSpace = receivingWallet, UserId = user, Role = BudgetSpaceRole.Editor };
        receivingWallet.Members.Add(editor);
        var source = new Account { BudgetSpace = sendingWallet, Name = "Source" };
        var destination = new Account { BudgetSpace = receivingWallet, Name = "Destination" };
        database.Accounts.AddRange(source, destination);
        await database.SaveChangesAsync();

        var token = CancellationToken.None;
        var request = new TransferRequest(source.Id, destination.Id, 12.34m, new DateOnly(2026, 1, 1), "Original");
        var original = await transfers.CreateTransferAsync(user, request, token);
        Assert.NotNull(original);
        var debit = Assert.Single(await transactions.GetTransactionResponsesAsync(user, sendingWallet.Id, null, token));
        var credit = Assert.Single(await transactions.GetTransactionResponsesAsync(user, receivingWallet.Id, null, token));
        Assert.True(debit.CanDuplicateTransfer);
        Assert.True(credit.CanDuplicateTransfer);
        var copy = await transactions.GetTransferCopyAsync(user, credit.Id, token);
        Assert.NotNull(copy);
        Assert.Equal(copy, await transactions.GetTransferCopyAsync(user, debit.Id, token));
        Assert.Equal(source.Id, copy.SourceAccountId);
        Assert.Equal(destination.Id, copy.DestinationAccountId);
        Assert.False(copy.ShareNote);
        var saved = await transfers.CreateTransferAsync(user, request with { Description = "Copy" }, token);
        Assert.NotNull(saved);
        Assert.NotEqual(original.Id, saved.Id);
        Assert.Equal("Original", original.Description);
        Assert.Equal(2, database.Transactions.Count(item => item.TransferId == saved.Id));

        database.BudgetSpaceMembers.Remove(editor);
        await database.SaveChangesAsync();
        Assert.Null(await transactions.GetTransferCopyAsync(user, debit.Id, token));
        Assert.Null(await transactions.GetTransferCopyAsync(user, credit.Id, token));
        Assert.Null(await transfers.CreateTransferAsync(user, request, token));
        var remaining = await transactions.GetTransactionResponsesAsync(user, sendingWallet.Id, null, token);
        Assert.All(remaining, row => { Assert.False(row.CanDuplicateTransfer); Assert.Null(row.Description); });
    }
}
