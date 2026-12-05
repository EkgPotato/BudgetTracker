using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class BrowserSessionsAndBudgetPlanning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BrowserSessions",
                columns: table => new
                {
                    KeyHash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BrowserSessions", x => x.KeyHash);
                    table.ForeignKey(
                        name: "FK_BrowserSessions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CategoryLimits",
                columns: table => new
                {
                    BudgetSpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    Planned = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategoryLimits", x => new { x.BudgetSpaceId, x.Month, x.CategoryId });
                    table.CheckConstraint("CK_CategoryLimits_Planned", "[Planned] > 0");
                    table.ForeignKey(
                        name: "FK_CategoryLimits_BudgetSpaces_BudgetSpaceId",
                        column: x => x.BudgetSpaceId,
                        principalTable: "BudgetSpaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CategoryLimits_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecurringBills",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BudgetSpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsEnded = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurringBills", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecurringBills_BudgetSpaces_BudgetSpaceId",
                        column: x => x.BudgetSpaceId,
                        principalTable: "BudgetSpaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RecurringBillRevisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BillId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Frequency = table.Column<int>(type: "int", nullable: false),
                    FirstDueOn = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveUntil = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurringBillRevisions", x => x.Id);
                    table.CheckConstraint("CK_RecurringBillRevisions_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_RecurringBillRevisions_EffectiveUntil", "[EffectiveUntil] IS NULL OR [EffectiveUntil] >= [EffectiveFrom]");
                    table.CheckConstraint("CK_RecurringBillRevisions_Frequency", "[Frequency] IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "FK_RecurringBillRevisions_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringBillRevisions_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecurringBillRevisions_RecurringBills_BillId",
                        column: x => x.BillId,
                        principalTable: "RecurringBills",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RecurringBillOccurrences",
                columns: table => new
                {
                    BillId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DueOn = table.Column<DateOnly>(type: "date", nullable: false),
                    RevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    TransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DecisionVersion = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurringBillOccurrences", x => new { x.BillId, x.DueOn });
                    table.CheckConstraint("CK_RecurringBillOccurrences_Status", "([Status] = 1 AND [TransactionId] IS NOT NULL) OR ([Status] IN (0, 2) AND [TransactionId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_RecurringBillOccurrences_RecurringBillRevisions_RevisionId",
                        column: x => x.RevisionId,
                        principalTable: "RecurringBillRevisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RecurringBillOccurrences_Transactions_TransactionId",
                        column: x => x.TransactionId,
                        principalTable: "Transactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BrowserSessions_ExpiresAtUtc",
                table: "BrowserSessions",
                column: "ExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_BrowserSessions_UserId",
                table: "BrowserSessions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_CategoryLimits_CategoryId",
                table: "CategoryLimits",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillOccurrences_RevisionId",
                table: "RecurringBillOccurrences",
                column: "RevisionId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillOccurrences_TransactionId",
                table: "RecurringBillOccurrences",
                column: "TransactionId",
                unique: true,
                filter: "[TransactionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillRevisions_AccountId",
                table: "RecurringBillRevisions",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillRevisions_BillId",
                table: "RecurringBillRevisions",
                column: "BillId",
                unique: true,
                filter: "[EffectiveUntil] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillRevisions_BillId_EffectiveFrom",
                table: "RecurringBillRevisions",
                columns: new[] { "BillId", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillRevisions_CategoryId",
                table: "RecurringBillRevisions",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBills_BudgetSpaceId",
                table: "RecurringBills",
                column: "BudgetSpaceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BrowserSessions");

            migrationBuilder.DropTable(
                name: "CategoryLimits");

            migrationBuilder.DropTable(
                name: "RecurringBillOccurrences");

            migrationBuilder.DropTable(
                name: "RecurringBillRevisions");

            migrationBuilder.DropTable(
                name: "RecurringBills");
        }
    }
}
