using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Finance.Api.Features.Transactions;
using Finance.Api.Features.Accounts;
using Finance.Api.Features.Reports;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Domain.Services;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Finance.Tests;

public sealed class TransactionPagingTests
{
    [Fact]
    public async Task Page_filters_orders_and_excludes_other_owners()
    {
        await using var database = CreateDatabase();
        var first = new Account { Name = "First", BudgetSpace = BudgetSpaceFixture.Create("owner-a", "A") };
        var other = new Account { Name = "Other", BudgetSpace = BudgetSpaceFixture.Create("owner-b", "B") };
        var date = new DateOnly(2026, 11, 1);
        database.AddRange(first, other,
            new FinancialTransaction { Account = first, Kind = TransactionKind.Expense, Amount = 1m, OccurredOn = date },
            new FinancialTransaction { Account = first, Kind = TransactionKind.Expense, Amount = 2m, OccurredOn = date.AddDays(1) },
            new FinancialTransaction { Account = first, Kind = TransactionKind.Income, Amount = 3m, OccurredOn = date.AddDays(1) },
            new FinancialTransaction { Account = other, Kind = TransactionKind.Expense, Amount = 4m, OccurredOn = date.AddDays(1) });
        await database.SaveChangesAsync();

        var page = await new TransactionsService(database).GetTransactionPageAsync("owner-a", new TransactionPageQuery
        {
            Kinds = [TransactionKind.Expense], From = date, To = date.AddDays(1), Offset = 0, Limit = 1
        }, CancellationToken.None);

        Assert.Equal(2, page.Total);
        Assert.Single(page.Items);
        Assert.Equal(2m, page.Items[0].Amount);
        Assert.Equal(1, page.Limit);
    }

    [Fact]
    public async Task Page_sorts_signed_amounts_before_taking_page_and_orders_ties_by_recency()
    {
        await using var database = CreateDatabase();
        var account = new Account { Name = "Account", BudgetSpace = BudgetSpaceFixture.Create("owner", "Budget") };
        var day = new DateOnly(2026, 11, 1);
        var older = new FinancialTransaction { Account = account, Kind = TransactionKind.Expense, Amount = 10m, OccurredOn = day };
        var newer = new FinancialTransaction { Account = account, Kind = TransactionKind.TransferDebit, Amount = 10m, OccurredOn = day.AddDays(1) };
        var income = new FinancialTransaction { Account = account, Kind = TransactionKind.Income, Amount = 1m, OccurredOn = day };
        database.AddRange(account, older, newer, income);
        await database.SaveChangesAsync();
        var service = new TransactionsService(database);

        var highest = await service.GetTransactionPageAsync("owner", new TransactionPageQuery
        {
            SortBy = TransactionSortColumn.Amount, SortDirection = TransactionSortDirection.Descending, Limit = 1
        }, CancellationToken.None);
        var firstAscending = await service.GetTransactionPageAsync("owner", new TransactionPageQuery
        {
            SortBy = TransactionSortColumn.Amount, SortDirection = TransactionSortDirection.Ascending, Limit = 1
        }, CancellationToken.None);
        var secondAscending = await service.GetTransactionPageAsync("owner", new TransactionPageQuery
        {
            SortBy = TransactionSortColumn.Amount, SortDirection = TransactionSortDirection.Ascending, Offset = 1, Limit = 1
        }, CancellationToken.None);

        Assert.Equal(income.Id, Assert.Single(highest.Items).Id);
        Assert.Equal(newer.Id, Assert.Single(firstAscending.Items).Id);
        Assert.Equal(older.Id, Assert.Single(secondAscending.Items).Id);
    }

    [Fact]
    public async Task Balances_and_report_include_only_correct_transaction_types()
    {
        await using var database = CreateDatabase();
        var account = new Account { Name = "Account", BudgetSpace = BudgetSpaceFixture.Create("owner", "Budget") };
        var date = new DateOnly(2026, 11, 1);
        database.AddRange(account,
            new FinancialTransaction { Account = account, Kind = TransactionKind.OpeningBalance, Amount = 10m, OccurredOn = date },
            new FinancialTransaction { Account = account, Kind = TransactionKind.Income, Amount = 100m, OccurredOn = date },
            new FinancialTransaction { Account = account, Kind = TransactionKind.Expense, Amount = 30m, OccurredOn = date },
            new FinancialTransaction { Account = account, Kind = TransactionKind.TransferCredit, Amount = 5m, OccurredOn = date },
            new FinancialTransaction { Account = account, Kind = TransactionKind.TransferDebit, Amount = 20m, OccurredOn = date });
        await database.SaveChangesAsync();

        var accounts = new AccountsService(database);
        var reports = new ReportsService(database, accounts, new TransactionsService(database));
        var balances = await accounts.GetAccountBalancesAsync("owner", null, CancellationToken.None);
        var report = await reports.GetReportCategoriesAsync("owner", date, date, null, CancellationToken.None);

        var balance = Assert.Single(balances).Balance;
        Assert.Equal(65m, balance);
        Assert.Equal(BalanceCalculator.Sum(account.Transactions), balance);
        Assert.Equal(2, report.Count);
        Assert.Equal(100m, report.Single(item => item.Kind == TransactionKind.Income).Total);
        Assert.Equal(30m, report.Single(item => item.Kind == TransactionKind.Expense).Total);
    }

    private static FinanceDbContext CreateDatabase() => new(new DbContextOptionsBuilder<FinanceDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
}
