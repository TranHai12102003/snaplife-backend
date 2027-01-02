using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SL.Infrastructures.Migrations
{
    /// <inheritdoc />
    public partial class RemoveMemoryMapPermission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DELETE FROM [AspNetRoleClaims] WHERE [ClaimType] = N'perm:MEMORY_MAP';
DELETE FROM [AspNetUserClaims] WHERE [ClaimType] = N'perm:MEMORY_MAP';
DELETE FROM [ActionInFunctions] WHERE [FunctionId] = N'MEMORY_MAP';
");

            migrationBuilder.DeleteData(
                table: "ActionInFunctions",
                keyColumns: new[] { "ActionId", "FunctionId" },
                keyValues: new object[] { 1L, "MEMORY_MAP" });

            migrationBuilder.DeleteData(
                table: "Functions",
                keyColumn: "Id",
                keyValue: "MEMORY_MAP");

            migrationBuilder.UpdateData(
                table: "Functions",
                keyColumn: "Id",
                keyValue: "CHAT",
                column: "SortOrder",
                value: 25);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Functions",
                keyColumn: "Id",
                keyValue: "CHAT",
                column: "SortOrder",
                value: 26);

            migrationBuilder.InsertData(
                table: "Functions",
                columns: new[] { "Id", "CssClass", "IsActive", "Name", "ParentId", "SortOrder", "Url" },
                values: new object[] { "MEMORY_MAP", "map-pin", true, "Bản đồ kỷ niệm", "APP", 25, "/map" });

            migrationBuilder.InsertData(
                table: "ActionInFunctions",
                columns: new[] { "ActionId", "FunctionId" },
                values: new object[] { 1L, "MEMORY_MAP" });

            migrationBuilder.Sql(@"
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
    }
}
