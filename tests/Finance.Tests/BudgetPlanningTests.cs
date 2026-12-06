using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Finance.Api.Errors;
using Finance.Api.Features.BudgetPlanning;
using Finance.Api.Features.BudgetSpaces;
using Finance.Api.Features.Transactions;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Infrastructure.Data;
using Finance.Infrastructure.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Finance.Tests;

public sealed class BudgetPlanningTests
{
    private const string Owner = "owner";
    private const string Editor = "editor";
    private static readonly CancellationToken Token = CancellationToken.None;

    [Fact]
    public async Task Monthly_limits_count_descendant_expenses_and_copy_without_overwriting()
    {
        await using var database = new FinanceDbContext(CreateOptions());
        var (wallet, account, category, child) = await SeedWalletAsync(database);
        var limits = new CategoryLimitsService(database, new BudgetSpaceAccess(database));
        var december = new DateOnly(2026, 12, 1);
        var january = december.AddMonths(1);
        database.Transactions.AddRange(
            new FinancialTransaction { AccountId = account.Id, CategoryId = category.Id, Kind = TransactionKind.Expense,
                Amount = 20m, OccurredOn = december },
            new FinancialTransaction { AccountId = account.Id, CategoryId = child.Id, Kind = TransactionKind.Expense,
                Amount = 90m, OccurredOn = december.AddDays(30) },
            new FinancialTransaction { AccountId = account.Id, CategoryId = child.Id, Kind = TransactionKind.Expense,
                Amount = 10m, OccurredOn = january },
            new FinancialTransaction { AccountId = account.Id, Kind = TransactionKind.OpeningBalance,
                Amount = 200m, OccurredOn = december });
        await database.SaveChangesAsync(Token);

        await limits.SaveAsync(Owner, wallet.Id, category.Id, december, new CategoryLimitRequest(100m), Token);
        await limits.SaveAsync(Editor, wallet.Id, child.Id, december,
            new CategoryLimitRequest(80m, Description: "  Internet bill  "), Token);
        var month = await limits.ListAsync(Editor, wallet.Id, december, Token);
        var parent = Assert.Single(month, item => item.CategoryId == category.Id);
        Assert.Equal(110m, parent.Spent);
        Assert.Equal(-10m, parent.Remaining);
        var decemberChild = Assert.Single(month, item => item.CategoryId == child.Id);
        Assert.Equal(90m, decemberChild.Spent);
        Assert.Equal("Internet bill", decemberChild.Description);

        await limits.SaveAsync(Editor, wallet.Id, category.Id, january, new CategoryLimitRequest(180m), Token);
        await limits.CopyFromPreviousAsync(Editor, wallet.Id, january, Token);
        await limits.CopyFromPreviousAsync(Editor, wallet.Id, january, Token);
        var copied = await limits.ListAsync(Owner, wallet.Id, january, Token);
        var januaryParent = Assert.Single(copied, item => item.CategoryId == category.Id);
        Assert.Equal(180m, januaryParent.Planned);
        Assert.Equal(10m, januaryParent.Spent);
        var januaryChild = Assert.Single(copied, item => item.CategoryId == child.Id);
        Assert.Equal(80m, januaryChild.Planned);
        Assert.Equal(decemberChild.Description, januaryChild.Description);
        Assert.Null(januaryParent.Description);
        await limits.SaveAsync(Editor, wallet.Id, child.Id, january,
            new CategoryLimitRequest(85m, januaryChild.Version), Token);
        var amountOnlyUpdate = Assert.Single(await limits.ListAsync(Editor, wallet.Id, january, Token),
            item => item.CategoryId == child.Id);
        Assert.Equal(januaryChild.Description, amountOnlyUpdate.Description);
        await limits.SaveAsync(Editor, wallet.Id, child.Id, january,
            new CategoryLimitRequest(85m, amountOnlyUpdate.Version, ""), Token);
        Assert.Null(Assert.Single(await limits.ListAsync(Editor, wallet.Id, january, Token),
            item => item.CategoryId == child.Id).Description);
        var stale = await Assert.ThrowsAsync<ApiProblemException>(() => limits.SaveAsync(Editor, wallet.Id, category.Id,
            january, new CategoryLimitRequest(250m, parent.Version), Token));
        Assert.Equal(409, stale.StatusCode);
        var forbidden = await Assert.ThrowsAsync<ApiProblemException>(() => limits.ListAsync("outsider", wallet.Id,
            january, Token));
        Assert.Equal(404, forbidden.StatusCode);
    }

    [Fact]
    public async Task Concurrent_limit_updates_reject_one_stale_write()
    {
        var options = CreateOptions();
        await using var database = new FinanceDbContext(options);
        var (wallet, _, category, _) = await SeedWalletAsync(database);
        var limits = new CategoryLimitsService(database, new BudgetSpaceAccess(database));
        var month = new DateOnly(2026, 12, 1);
        await limits.SaveAsync(Owner, wallet.Id, category.Id, month, new CategoryLimitRequest(100m), Token);
        var existing = Assert.Single(await limits.ListAsync(Editor, wallet.Id, month, Token));
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = UpdateAsync(Owner, 125m);
        var editor = UpdateAsync(Editor, 130m);
        start.SetResult();
        var outcomes = await Task.WhenAll(owner, editor);

        Assert.Single(outcomes, status => status == 204);
        Assert.Single(outcomes, status => status == 409);
        var updated = Assert.Single(await limits.ListAsync(Editor, wallet.Id, month, Token));
        Assert.Contains(updated.Planned, new[] { 125m, 130m });
        Assert.NotEqual(existing.Version, updated.Version);

        async Task<int> UpdateAsync(string userId, decimal planned)
        {
            await start.Task;
            await using var context = new FinanceDbContext(options);
            try
            {
                await new CategoryLimitsService(context, new BudgetSpaceAccess(context)).SaveAsync(userId, wallet.Id,
                    category.Id, month, new CategoryLimitRequest(planned, existing.Version), Token);
                return 204;
            }
            catch (ApiProblemException exception)
            {
                return exception.StatusCode;
            }
        }
    }

    [Fact]
    public async Task Two_simultaneous_confirmations_record_one_payment_and_deletion_reopens_it()
    {
        var options = CreateOptions();
        await using var database = new FinanceDbContext(options);
        var (wallet, account, category, _) = await SeedWalletAsync(database);
        var today = new DateOnly(2026, 12, 3);
        var time = new FixtureTime(new DateTimeOffset(2026, 12, 2, 23, 30, 0, TimeSpan.Zero));
        var bills = new RecurringBillsService(database, new BudgetSpaceAccess(database), time);
        await bills.CreateAsync(Editor, wallet.Id,
            new RecurringBillRequest("Electricity", 120m, account.Id, category.Id, today, BillFrequency.Weekly), Token);
        var view = await bills.ListAsync(Owner, wallet.Id, Token);
        var occurrence = Assert.Single(view.Occurrences, item => item.DueOn == today);
        Assert.Contains(view.Occurrences, item => item.DueOn == today.AddDays(28));
        var payment = new ResolveBillOccurrenceRequest(BillOccurrenceStatus.Paid, occurrence.Version, 125m, today);

        await using var ownerDatabase = new FinanceDbContext(options);
        await using var editorDatabase = new FinanceDbContext(options);
        var ownerBills = new RecurringBillsService(ownerDatabase, new BudgetSpaceAccess(ownerDatabase), time);
        var editorBills = new RecurringBillsService(editorDatabase, new BudgetSpaceAccess(editorDatabase), time);
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = ConfirmAsync(ownerBills, Owner);
        var editor = ConfirmAsync(editorBills, Editor);
        start.SetResult();
        await Task.WhenAll(owner, editor);
        await bills.ResolveAsync(Editor, wallet.Id, occurrence.BillId, today, payment, Token);
        foreach (var conflictingPayment in new[]
        {
            payment with { Amount = 126m },
            payment with { OccurredOn = today.AddDays(-1) }
        })
        {
            var conflict = await Assert.ThrowsAsync<ApiProblemException>(() => bills.ResolveAsync(Owner, wallet.Id,
                occurrence.BillId, today, conflictingPayment, Token));
            Assert.Equal(409, conflict.StatusCode);
        }

        var expense = Assert.Single(await database.Transactions.AsNoTracking()
            .Where(item => item.AccountId == account.Id).ToListAsync(Token));
        Assert.Equal(125m, expense.Amount);
        Assert.DoesNotContain((await bills.ListAsync(Editor, wallet.Id, Token)).Occurrences, item => item.DueOn == today);
        Assert.True(await new TransactionsService(database).DeleteTransactionAsync(Editor, expense.Id, expense.Version, Token));
        var reopened = Assert.Single((await bills.ListAsync(Editor, wallet.Id, Token)).Occurrences, item => item.DueOn == today);
        Assert.NotEqual(occurrence.Version, reopened.Version);
        var stale = await Assert.ThrowsAsync<ApiProblemException>(() => bills.ResolveAsync(Editor, wallet.Id, occurrence.BillId,
            today, payment, Token));
        Assert.Equal(409, stale.StatusCode);
        await bills.ResolveAsync(Editor, wallet.Id, occurrence.BillId, today,
            new ResolveBillOccurrenceRequest(BillOccurrenceStatus.Skipped, reopened.Version, null, null), Token);
        Assert.False(await database.Transactions.AnyAsync(item => item.AccountId == account.Id, Token));
        Assert.DoesNotContain((await bills.ListAsync(Editor, wallet.Id, Token)).Occurrences, item => item.DueOn == today);

        async Task ConfirmAsync(RecurringBillsService service, string userId)
        {
            await start.Task;
            await service.ResolveAsync(userId, wallet.Id, occurrence.BillId, today, payment, Token);
        }
    }

    [Fact]
    public async Task Monthly_and_yearly_terms_keep_the_anchor_and_edits_preserve_overdue_occurrences()
    {
        await using var database = new FinanceDbContext(CreateOptions());
        var (wallet, account, category, _) = await SeedWalletAsync(database);
        var time = new FixtureTime(new DateTimeOffset(2028, 1, 31, 10, 0, 0, TimeSpan.Zero));
        var bills = new RecurringBillsService(database, new BudgetSpaceAccess(database), time);
        var monthly = new RecurringBillRequest("Monthly", 100m, account.Id, category.Id, new DateOnly(2028, 1, 31),
            BillFrequency.Monthly);
        var yearly = monthly with { Name = "Yearly", FirstDueOn = new DateOnly(2028, 2, 29), Frequency = BillFrequency.Yearly };
        await bills.CreateAsync(Owner, wallet.Id, monthly, Token);
        await bills.CreateAsync(Editor, wallet.Id, yearly, Token);

        time.Now = new DateTimeOffset(2028, 3, 5, 10, 0, 0, TimeSpan.Zero);
        var firstView = await bills.ListAsync(Editor, wallet.Id, Token);
        var monthlyRule = Assert.Single(firstView.Rules, rule => rule.Name == monthly.Name);
        Assert.Equal(new[] { new DateOnly(2028, 1, 31), new DateOnly(2028, 2, 29), new DateOnly(2028, 3, 31) },
            firstView.Occurrences.Where(item => item.BillId == monthlyRule.Id).Select(item => item.DueOn));
        await bills.UpdateAsync(Editor, wallet.Id, monthlyRule.Id, monthly with { Amount = 200m, Version = monthlyRule.Version }, Token);
        var revised = (await bills.ListAsync(Editor, wallet.Id, Token)).Occurrences.Where(item => item.BillId == monthlyRule.Id).ToList();
        Assert.Equal(new[] { 100m, 100m, 200m }, revised.Select(item => item.Amount));

        time.Now = new DateTimeOffset(2029, 2, 20, 10, 0, 0, TimeSpan.Zero);
        var nextYear = await bills.ListAsync(Owner, wallet.Id, Token);
        Assert.Contains(nextYear.Occurrences, item => item.Name == yearly.Name && item.DueOn == new DateOnly(2029, 2, 28));
        var latestRule = Assert.Single(nextYear.Rules, rule => rule.Id == monthlyRule.Id);
        await bills.EndAsync(Editor, wallet.Id, latestRule.Id, latestRule.Version, Token);
        var ended = await bills.ListAsync(Owner, wallet.Id, Token);
        Assert.DoesNotContain(ended.Rules, rule => rule.Id == monthlyRule.Id);
        Assert.DoesNotContain(ended.Occurrences, item => item.BillId == monthlyRule.Id && item.DueOn >= new DateOnly(2029, 2, 21));
        Assert.Contains(ended.Occurrences, item => item.BillId == monthlyRule.Id && item.DueOn == monthly.FirstDueOn);
    }

    private static DbContextOptions<FinanceDbContext> CreateOptions()
    {
        var builder = new DbContextOptionsBuilder<FinanceDbContext>();
        var sql = Environment.GetEnvironmentVariable("FINANCE_SHARING_TEST_SQL");
        if (sql is null) return builder.UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        if (!new SqlConnectionStringBuilder(sql).InitialCatalog.StartsWith("Finance_Sharing_Verification", StringComparison.Ordinal))
            throw new InvalidOperationException("Use a dedicated Finance_Sharing_Verification database for SQL tests.");
        return builder.UseSqlServer(sql).Options;
    }

    private static async Task<(BudgetSpace Wallet, Account Account, Category Category, Category Child)> SeedWalletAsync(
        FinanceDbContext database)
    {
        foreach (var id in new[] { Owner, Editor })
            if (!await database.Users.AnyAsync(user => user.Id == id, Token))
                database.Users.Add(new FinanceUser { Id = id });
        var wallet = BudgetSpaceFixture.Create(Owner, $"Home {Guid.NewGuid():N}");
        wallet.Members.Add(new BudgetSpaceMember { BudgetSpaceId = wallet.Id, UserId = Editor, Role = BudgetSpaceRole.Editor });
        var account = new Account { Name = "Checking", BudgetSpace = wallet };
        var category = new Category { Name = "Home", AppliesTo = TransactionKind.Expense, BudgetSpace = wallet };
        var child = new Category { Name = "Utilities", AppliesTo = TransactionKind.Expense, BudgetSpace = wallet,
            ParentCategory = category };
        database.AddRange(wallet, account, category, child);
        await database.SaveChangesAsync(Token);
        return (wallet, account, category, child);
    }

    private sealed class FixtureTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
