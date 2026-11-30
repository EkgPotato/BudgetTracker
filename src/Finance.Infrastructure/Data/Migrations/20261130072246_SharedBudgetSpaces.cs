using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class SharedBudgetSpaces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsNoteShared",
                table: "Transfers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "Version",
                table: "Transactions",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.Sql("UPDATE [Transactions] SET [Version] = NEWID();");

            migrationBuilder.CreateTable(
                name: "BudgetSpaceInvitations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BudgetSpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    TokenHash = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    Role = table.Column<int>(type: "int", nullable: false),
                    ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ClosedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BudgetSpaceInvitations", x => x.Id);
                    table.CheckConstraint("CK_BudgetSpaceInvitations_Role", "[Role] IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_BudgetSpaceInvitations_BudgetSpaces_BudgetSpaceId",
                        column: x => x.BudgetSpaceId,
                        principalTable: "BudgetSpaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BudgetSpaceMembers",
                columns: table => new
                {
                    BudgetSpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Role = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BudgetSpaceMembers", x => new { x.BudgetSpaceId, x.UserId })
                        .Annotation("SqlServer:Clustered", false);
                    table.CheckConstraint("CK_BudgetSpaceMembers_Role", "[Role] IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_BudgetSpaceMembers_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BudgetSpaceMembers_BudgetSpaces_BudgetSpaceId",
                        column: x => x.BudgetSpaceId,
                        principalTable: "BudgetSpaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                INSERT INTO [BudgetSpaceMembers] ([BudgetSpaceId], [UserId], [Role])
                SELECT [Id], [OwnerId], 1 FROM [BudgetSpaces];
                """);

            migrationBuilder.CreateIndex(
                name: "IX_BudgetSpaceInvitations_BudgetSpaceId_NormalizedEmail",
                table: "BudgetSpaceInvitations",
                columns: new[] { "BudgetSpaceId", "NormalizedEmail" },
                unique: true,
                filter: "[ClosedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BudgetSpaceInvitations_TokenHash",
                table: "BudgetSpaceInvitations",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BudgetSpaceMembers_UserId",
                table: "BudgetSpaceMembers",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BudgetSpaceInvitations");

            migrationBuilder.DropTable(
                name: "BudgetSpaceMembers");

            migrationBuilder.DropColumn(
                name: "IsNoteShared",
                table: "Transfers");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Transactions");
        }
    }
}
