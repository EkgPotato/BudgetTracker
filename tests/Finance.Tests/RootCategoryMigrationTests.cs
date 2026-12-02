using System;
using System.Linq;
using System.Threading.Tasks;
using Finance.Domain.Entities;
using Finance.Domain.Enums;
using Finance.Infrastructure.Data;
using Finance.Infrastructure.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace Finance.Tests;

public sealed class RootCategoryMigrationTests
{
    private const string PreviousMigration = "20261130072246_SharedBudgetSpaces";
    private const string RootIndex = "IX_Categories_Root_BudgetSpaceId_AppliesTo_Name";
    private const string SqlVariable = "FINANCE_SHARING_TEST_SQL";

    [Fact]
    public void Sql_script_creates_filtered_root_category_index_and_model_matches_its_snapshot()
    {
        using var database = CreateDatabase("Server=(local);Database=Finance_Verification;Integrated Security=true");
        var script = database.GetService<IMigrator>().GenerateScript(PreviousMigration);

        Assert.Contains($"CREATE UNIQUE INDEX [{RootIndex}]", script);
        Assert.Contains("WHERE [ParentCategoryId] IS NULL", script);
        Assert.False(database.Database.HasPendingModelChanges());
    }

    [SqlServerFact]
    public async Task Legacy_duplicate_names_are_disambiguated_with_relationships_preserved()
    {
        var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(SqlVariable));
        if (!connection.InitialCatalog.StartsWith("Finance_Sharing_Verification", StringComparison.Ordinal))
            throw new InvalidOperationException("Use a dedicated Finance_Sharing_Verification database for SQL tests.");
        connection.InitialCatalog = $"Finance_Sharing_Verification_Migration_{Guid.NewGuid():N}";
        await using var database = CreateDatabase(connection.ConnectionString);

        try
        {
            await database.GetService<IMigrator>().MigrateAsync(PreviousMigration);
            var user = new FinanceUser { UserName = "migration@example.test", Email = "migration@example.test" };
            var budget = BudgetSpaceFixture.Create(user.Id, "Home");
            var account = new Account { BudgetSpace = budget, Name = "Main", Type = AccountType.Bank };
            var longName = new string('a', 100);
            var first = new Category { BudgetSpace = budget, Name = longName, AppliesTo = TransactionKind.Expense };
            var second = new Category { BudgetSpace = budget, Name = longName, AppliesTo = TransactionKind.Expense };
            var existingSuffix = new Category
            {
                BudgetSpace = budget,
                Name = longName[..96] + " (2)",
                AppliesTo = TransactionKind.Expense
            };
            var income = new Category { BudgetSpace = budget, Name = longName, AppliesTo = TransactionKind.Income };
            var child = new Category
            {
                BudgetSpace = budget,
                ParentCategory = second,
                Name = "Child",
                AppliesTo = TransactionKind.Expense
            };
            var expense = new FinancialTransaction
            {
                Account = account,
                Category = second,
                Amount = 25m,
                Kind = TransactionKind.Expense,
                OccurredOn = new DateOnly(2026, 12, 1)
            };
            database.AddRange(user, budget, account, first, second, existingSuffix, income, child, expense);
            await database.SaveChangesAsync();
            database.ChangeTracker.Clear();

            await database.Database.MigrateAsync();
            var savedCategories = await database.Categories.ToDictionaryAsync(category => category.Id);
            Assert.Equal(5, savedCategories.Count);
            Assert.Equal(second.Id, savedCategories[child.Id].ParentCategoryId);
            Assert.Equal(second.Id, (await database.Transactions.SingleAsync()).CategoryId);
            Assert.Equal(longName, savedCategories[income.Id].Name);
            Assert.Equal(existingSuffix.Name, savedCategories[existingSuffix.Id].Name);
            var deduplicatedNames = new[] { savedCategories[first.Id].Name, savedCategories[second.Id].Name };
            Assert.Contains(longName, deduplicatedNames);
            Assert.Contains(longName[..96] + " (3)", deduplicatedNames);

            database.Categories.Add(new Category
            {
                BudgetSpaceId = budget.Id,
                Name = longName,
                AppliesTo = TransactionKind.Expense
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync());
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }

    private static FinanceDbContext CreateDatabase(string connectionString) =>
        new(new DbContextOptionsBuilder<FinanceDbContext>().UseSqlServer(connectionString).Options);

    private sealed class SqlServerFactAttribute : FactAttribute
    {
        public SqlServerFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(SqlVariable)))
                Skip = $"Set {SqlVariable} to run SQL Server migration tests.";
        }
    }
}
