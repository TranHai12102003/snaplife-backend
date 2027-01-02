using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SL.Infrastructures.Migrations
{
    /// <inheritdoc />
    public partial class AddUserSettingsAndReplaceSquadsWithMemoryMap : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM [ActionInFunctions] WHERE [FunctionId] = N'SQUADS';");

            migrationBuilder.DeleteData(
                table: "ActionInFunctions",
                keyColumns: new[] { "ActionId", "FunctionId" },
                keyValues: new object[] { 1L, "SQUADS" });

            migrationBuilder.DeleteData(
                table: "ActionInFunctions",
                keyColumns: new[] { "ActionId", "FunctionId" },
                keyValues: new object[] { 2L, "SQUADS" });

            migrationBuilder.DeleteData(
                table: "ActionInFunctions",
                keyColumns: new[] { "ActionId", "FunctionId" },
                keyValues: new object[] { 4L, "SQUADS" });

            migrationBuilder.DeleteData(
                table: "ActionInFunctions",
                keyColumns: new[] { "ActionId", "FunctionId" },
                keyValues: new object[] { 8L, "SQUADS" });

            migrationBuilder.DeleteData(
                table: "ActionInFunctions",
                keyColumns: new[] { "ActionId", "FunctionId" },
                keyValues: new object[] { 32L, "SQUADS" });

            migrationBuilder.DeleteData(
                table: "ActionInFunctions",
                keyColumns: new[] { "ActionId", "FunctionId" },
                keyValues: new object[] { 64L, "SQUADS" });

            migrationBuilder.DeleteData(
                table: "Functions",
                keyColumn: "Id",
                keyValue: "SQUADS");

            migrationBuilder.DropColumn(
                name: "GroupId",
                table: "Posts");

            migrationBuilder.DropColumn(
                name: "GroupId",
                table: "Conversations");

            migrationBuilder.CreateTable(
                name: "UserSettings",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    MonthlyExpenseBudget = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserSettings_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Functions",
                columns: new[] { "Id", "CssClass", "IsActive", "Name", "ParentId", "SortOrder", "Url" },
                values: new object[] { "MEMORY_MAP", "map-pin", true, "Bản đồ kỷ niệm", "APP", 25, "/map" });

            migrationBuilder.InsertData(
                table: "ActionInFunctions",
                columns: new[] { "ActionId", "FunctionId" },
                values: new object[] { 1L, "MEMORY_MAP" });

            migrationBuilder.CreateIndex(
                name: "IX_UserSettings_UserId",
                table: "UserSettings",
                column: "UserId",
                unique: true);

            migrationBuilder.Sql(@"
DELETE FROM [AspNetRoleClaims] WHERE [ClaimType] = N'perm:SQUADS';
DELETE FROM [AspNetUserClaims] WHERE [ClaimType] = N'perm:SQUADS';

INSERT INTO [AspNetRoleClaims] ([RoleId], [ClaimType], [ClaimValue])
SELECT r.[Id], N'perm:MEMORY_MAP', N'1'
FROM [AspNetRoles] r
WHERE r.[NormalizedName] IN (N'ADMINISTRATOR', N'MODERATOR', N'MEMBER')
  AND NOT EXISTS (
      SELECT 1
      FROM [AspNetRoleClaims] rc
      WHERE rc.[RoleId] = r.[Id] AND rc.[ClaimType] = N'perm:MEMORY_MAP'
  );
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DELETE FROM [AspNetRoleClaims] WHERE [ClaimType] = N'perm:MEMORY_MAP';
DELETE FROM [AspNetUserClaims] WHERE [ClaimType] = N'perm:MEMORY_MAP';
DELETE FROM [ActionInFunctions] WHERE [FunctionId] = N'MEMORY_MAP';
");

            migrationBuilder.DropTable(
                name: "UserSettings");

            migrationBuilder.DeleteData(
                table: "ActionInFunctions",
                keyColumns: new[] { "ActionId", "FunctionId" },
                keyValues: new object[] { 1L, "MEMORY_MAP" });

            migrationBuilder.DeleteData(
                table: "Functions",
                keyColumn: "Id",
                keyValue: "MEMORY_MAP");

            migrationBuilder.AddColumn<long>(
                name: "GroupId",
                table: "Posts",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "GroupId",
                table: "Conversations",
                type: "bigint",
                nullable: true);

            migrationBuilder.InsertData(
                table: "Functions",
                columns: new[] { "Id", "CssClass", "IsActive", "Name", "ParentId", "SortOrder", "Url" },
                values: new object[] { "SQUADS", "receipt-text", true, "Hội nhóm & Chia tiền", "APP", 25, "/squads" });

            migrationBuilder.InsertData(
                table: "ActionInFunctions",
                columns: new[] { "ActionId", "FunctionId" },
                values: new object[,]
                {
                    { 1L, "SQUADS" },
                    { 2L, "SQUADS" },
                    { 4L, "SQUADS" },
                    { 8L, "SQUADS" },
                    { 32L, "SQUADS" },
                    { 64L, "SQUADS" }
                });

            migrationBuilder.Sql(@"
INSERT INTO [AspNetRoleClaims] ([RoleId], [ClaimType], [ClaimValue])
SELECT r.[Id], N'perm:SQUADS', N'111'
FROM [AspNetRoles] r
WHERE r.[NormalizedName] IN (N'ADMINISTRATOR', N'MODERATOR', N'MEMBER')
  AND NOT EXISTS (
      SELECT 1
      FROM [AspNetRoleClaims] rc
      WHERE rc.[RoleId] = r.[Id] AND rc.[ClaimType] = N'perm:SQUADS'
  );
");
        }
    }
}
