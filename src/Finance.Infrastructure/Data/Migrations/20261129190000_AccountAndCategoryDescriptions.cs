using Finance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Data.Migrations;

[DbContext(typeof(FinanceDbContext))]
[Migration("20261129190000_AccountAndCategoryDescriptions")]
public partial class AccountAndCategoryDescriptions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Description",
            table: "Accounts",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Description",
            table: "Categories",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: true);

        // Historical account kinds are now presented as a personal account.
        migrationBuilder.Sql("UPDATE [Accounts] SET [Type] = 1 WHERE [Type] NOT IN (1, 2)");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "Description", table: "Accounts");
        migrationBuilder.DropColumn(name: "Description", table: "Categories");
    }
}
