using System;
using System.Threading;
using System.Threading.Tasks;
using Finance.Api.Features.Accounts;
using Finance.Api.Features.Reports;
using Finance.Api.Features.Transactions;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Finance.Tests.Features.Reports;

public sealed class ReportsService_ReportAsync
{
    [Fact]
    public async Task ReportAsync_ShouldExcludeOpeningBalances_WhenCalculatingTotalsAndCategories()
    {
        // Arrange
        var date = new DateOnly(2026, 11, 1);
        await using var database = CreateDatabase();
        var reports = await SeedReportAsync(database,
        [
            new FinancialTransaction { Kind = TransactionKind.OpeningBalance, Amount = 15_000m, OccurredOn = date },
            new FinancialTransaction { Kind = TransactionKind.Income, Amount = 8_000m, OccurredOn = date, Category = new Category { Name = "Pensja" } },
            new FinancialTransaction { Kind = TransactionKind.Expense, Amount = 1_200m, OccurredOn = date, Category = new Category { Name = "Mieszkanie" } }
        ]);

        // Act
        var result = await reports.ReportAsync("user", date, date.AddMonths(1).AddDays(-1), null, CancellationToken.None);

        // Assert
        Assert.Equal(8_000m, result.Income);
        Assert.Equal(1_200m, result.Expenses);
        Assert.Equal(2, result.Categories.Count);
    }

    [Fact]
    public async Task ReportAsync_ShouldIncludeBoundaryDatesAndExcludeTransfers_WhenCalculatingReport()
    {
        // Arrange
        var from = new DateOnly(2026, 11, 10);
        await using var database = CreateDatabase();
        var reports = await SeedReportAsync(database,
        [
            new FinancialTransaction { Kind = TransactionKind.Expense, Amount = 10m, OccurredOn = from },
            new FinancialTransaction { Kind = TransactionKind.Income, Amount = 25m, OccurredOn = from.AddDays(1) },
            new FinancialTransaction { Kind = TransactionKind.TransferCredit, Amount = 99m, OccurredOn = from.AddDays(1) },
            new FinancialTransaction { Kind = TransactionKind.Expense, Amount = 30m, OccurredOn = from.AddDays(2) }
        ]);

        // Act
        var result = await reports.ReportAsync("user", from, from.AddDays(1), null, CancellationToken.None);

        // Assert
        Assert.Equal(25m, result.Income);
        Assert.Equal(10m, result.Expenses);
        Assert.Equal(2, result.Categories.Count);
    }

    private static async Task<ReportsService> SeedReportAsync(FinanceDbContext database, FinancialTransaction[] transactions)
    {
        var wallet = BudgetSpaceFixture.Create("user", "Report budget");
        var account = new Account { Name = "Report account", BudgetSpace = wallet };
        foreach (var transaction in transactions)
        {
            transaction.Account = account;
            if (transaction.Category is { } category)
            {
                category.BudgetSpace = wallet;
                category.AppliesTo = transaction.Kind;
            }
        }
        database.Transactions.AddRange(transactions);
        await database.SaveChangesAsync();
        return new ReportsService(database, new AccountsService(database), new TransactionsService(database));
    }

    private static FinanceDbContext CreateDatabase() => new(new DbContextOptionsBuilder<FinanceDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
}