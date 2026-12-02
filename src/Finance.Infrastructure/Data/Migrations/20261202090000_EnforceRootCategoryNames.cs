using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finance.Infrastructure.Data.Migrations;

[DbContext(typeof(FinanceDbContext))]
[Migration("20261202090000_EnforceRootCategoryNames")]
public sealed class EnforceRootCategoryNames : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Keep the first category of each group. Rename later rows without changing their IDs or relationships.
        migrationBuilder.Sql("""
            DECLARE @Id uniqueidentifier, @BudgetSpaceId uniqueidentifier, @AppliesTo int;
            DECLARE @Name nvarchar(100), @DuplicateNumber bigint;
            DECLARE @Suffix nvarchar(24), @BaseLength int, @Candidate nvarchar(124);

            DECLARE DuplicateRootNames CURSOR LOCAL STATIC READ_ONLY FOR
                SELECT [Id], [BudgetSpaceId], [AppliesTo], [Name], [DuplicateNumber]
                FROM (
                    SELECT [Id], [BudgetSpaceId], [AppliesTo], [Name],
                        ROW_NUMBER() OVER (PARTITION BY [BudgetSpaceId], [AppliesTo], [Name] ORDER BY [Id]) AS [DuplicateNumber]
                    FROM [Categories] WITH (TABLOCKX, HOLDLOCK)
                    WHERE [ParentCategoryId] IS NULL
                ) AS [RankedCategories]
                WHERE [DuplicateNumber] > 1
                ORDER BY [BudgetSpaceId], [AppliesTo], [Name], [DuplicateNumber];

            OPEN DuplicateRootNames;
            FETCH NEXT FROM DuplicateRootNames INTO @Id, @BudgetSpaceId, @AppliesTo, @Name, @DuplicateNumber;

            WHILE @@FETCH_STATUS = 0
            BEGIN
                WHILE 1 = 1
                BEGIN
                    SET @Suffix = N' (' + CONVERT(nvarchar(20), @DuplicateNumber) + N')';
                    SET @BaseLength = LEN(@Name);
                    SET @Candidate = LEFT(@Name, @BaseLength) + @Suffix;
                    WHILE DATALENGTH(@Candidate) > 200
                    BEGIN
                        SET @BaseLength -= 1;
                        SET @Candidate = LEFT(@Name, @BaseLength) + @Suffix;
                    END;

                    IF NOT EXISTS (
                        SELECT 1 FROM [Categories]
                        WHERE [BudgetSpaceId] = @BudgetSpaceId AND [AppliesTo] = @AppliesTo
                            AND [ParentCategoryId] IS NULL AND [Name] = @Candidate
                    ) BREAK;

                    SET @DuplicateNumber += 1;
                END;

                UPDATE [Categories] SET [Name] = @Candidate WHERE [Id] = @Id;
                FETCH NEXT FROM DuplicateRootNames INTO @Id, @BudgetSpaceId, @AppliesTo, @Name, @DuplicateNumber;
            END;

            CLOSE DuplicateRootNames;
            DEALLOCATE DuplicateRootNames;
            """);

        migrationBuilder.CreateIndex(
            name: "IX_Categories_Root_BudgetSpaceId_AppliesTo_Name",
            table: "Categories",
            columns: new[] { "BudgetSpaceId", "AppliesTo", "Name" },
            unique: true,
            filter: "[ParentCategoryId] IS NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_Categories_Root_BudgetSpaceId_AppliesTo_Name", table: "Categories");
    }
}
