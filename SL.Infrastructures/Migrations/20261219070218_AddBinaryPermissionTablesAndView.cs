using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SL.Infrastructures.Migrations
{
    /// <inheritdoc />
    public partial class AddBinaryPermissionTablesAndView : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Actions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Actions", x => x.Id);
                    table.CheckConstraint("CK_Actions_Id_PowerOfTwo", "[Id] > 0 AND ([Id] & ([Id] - 1)) = 0");
                });

            migrationBuilder.CreateTable(
                name: "Functions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Url = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    ParentId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CssClass = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Functions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Functions_Functions_ParentId",
                        column: x => x.ParentId,
                        principalTable: "Functions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ActionInFunctions",
                columns: table => new
                {
                    FunctionId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ActionId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ActionInFunctions", x => new { x.FunctionId, x.ActionId });
                    table.ForeignKey(
                        name: "FK_ActionInFunctions_Actions_ActionId",
                        column: x => x.ActionId,
                        principalTable: "Actions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ActionInFunctions_Functions_FunctionId",
                        column: x => x.FunctionId,
                        principalTable: "Functions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Actions",
                columns: new[] { "Id", "IsActive", "Name", "SortOrder" },
                values: new object[,]
                {
                    { 1L, true, "Xem", 1 },
                    { 2L, true, "Thêm mới", 2 },
                    { 4L, true, "Chỉnh sửa", 3 },
                    { 8L, true, "Xóa", 4 },
                    { 16L, true, "Kích hoạt", 5 },
                    { 32L, true, "Gán / Thu hồi quyền", 6 },
                    { 64L, true, "Duyệt / Xác nhận", 7 },
                    { 128L, true, "Nhập / Xuất", 8 },
                    { 256L, true, "Khóa / Ghim", 9 }
                });

            migrationBuilder.InsertData(
                table: "Functions",
                columns: new[] { "Id", "CssClass", "IsActive", "Name", "ParentId", "SortOrder", "Url" },
                values: new object[,]
                {
                    { "APP", "sparkles", true, "Tính năng ứng dụng", null, 20, "/app" },
                    { "SYSTEM", "shield", true, "Quản trị hệ thống", null, 10, "/admin" }
                });

            migrationBuilder.InsertData(
                table: "ActionInFunctions",
                columns: new[] { "ActionId", "FunctionId" },
                values: new object[,]
                {
                    { 1L, "APP" },
                    { 1L, "SYSTEM" }
                });

            migrationBuilder.InsertData(
                table: "Functions",
                columns: new[] { "Id", "CssClass", "IsActive", "Name", "ParentId", "SortOrder", "Url" },
                values: new object[,]
                {
                    { "ACTIONS", "sliders", true, "Quản lý hành động", "SYSTEM", 14, "/admin/actions" },
                    { "CHAT", "message-circle", true, "Trò chuyện & Tin nhắn", "APP", 26, "/chat" },
                    { "EXPENSES", "wallet", true, "Chi tiêu thị giác", "APP", 22, "/expenses" },
                    { "FILES", "image", true, "Tệp & Hình ảnh", "APP", 24, "/files" },
                    { "FRIENDS", "user-check", true, "Bạn bè & Hồ sơ", "APP", 23, "/friends" },
                    { "FUNCTIONS", "layout-grid", true, "Quản lý chức năng", "SYSTEM", 13, "/admin/functions" },
                    { "POSTS", "camera", true, "Khoảnh khắc & Bảng tin", "APP", 21, "/feed" },
                    { "ROLES", "key-round", true, "Quản lý vai trò", "SYSTEM", 12, "/admin/roles" },
                    { "SQUADS", "receipt-text", true, "Hội nhóm & Chia tiền", "APP", 25, "/squads" },
                    { "USERS", "users", true, "Quản lý người dùng", "SYSTEM", 11, "/admin/users" }
                });

            migrationBuilder.InsertData(
                table: "ActionInFunctions",
                columns: new[] { "ActionId", "FunctionId" },
                values: new object[,]
                {
                    { 1L, "ACTIONS" },
                    { 2L, "ACTIONS" },
                    { 4L, "ACTIONS" },
                    { 8L, "ACTIONS" },
                    { 16L, "ACTIONS" },
                    { 1L, "CHAT" },
                    { 2L, "CHAT" },
                    { 4L, "CHAT" },
                    { 8L, "CHAT" },
                    { 1L, "EXPENSES" },
                    { 2L, "EXPENSES" },
                    { 4L, "EXPENSES" },
                    { 8L, "EXPENSES" },
                    { 128L, "EXPENSES" },
                    { 1L, "FILES" },
                    { 2L, "FILES" },
                    { 8L, "FILES" },
                    { 1L, "FRIENDS" },
                    { 2L, "FRIENDS" },
                    { 4L, "FRIENDS" },
                    { 8L, "FRIENDS" },
                    { 256L, "FRIENDS" },
                    { 1L, "FUNCTIONS" },
                    { 2L, "FUNCTIONS" },
                    { 4L, "FUNCTIONS" },
                    { 8L, "FUNCTIONS" },
                    { 16L, "FUNCTIONS" },
                    { 1L, "POSTS" },
                    { 2L, "POSTS" },
                    { 4L, "POSTS" },
                    { 8L, "POSTS" },
                    { 256L, "POSTS" },
                    { 1L, "ROLES" },
                    { 2L, "ROLES" },
                    { 4L, "ROLES" },
                    { 8L, "ROLES" },
                    { 16L, "ROLES" },
                    { 32L, "ROLES" },
                    { 1L, "SQUADS" },
                    { 2L, "SQUADS" },
                    { 4L, "SQUADS" },
                    { 8L, "SQUADS" },
                    { 32L, "SQUADS" },
                    { 64L, "SQUADS" },
                    { 1L, "USERS" },
                    { 2L, "USERS" },
                    { 4L, "USERS" },
                    { 8L, "USERS" },
                    { 16L, "USERS" },
                    { 32L, "USERS" },
                    { 256L, "USERS" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ActionInFunctions_ActionId",
                table: "ActionInFunctions",
                column: "ActionId");

            migrationBuilder.CreateIndex(
                name: "IX_Functions_ParentId",
                table: "Functions",
                column: "ParentId");

            migrationBuilder.Sql("""
                CREATE OR ALTER VIEW dbo.Permissions
                AS
                SELECT
                    aif.FunctionId,
                    aif.ActionId,
                    r.Id AS RoleId
                FROM dbo.AspNetRoles r
                INNER JOIN dbo.AspNetRoleClaims rc
                    ON rc.RoleId = r.Id
                INNER JOIN dbo.ActionInFunctions aif
                    ON rc.ClaimType = CONCAT('perm:', aif.FunctionId)
                INNER JOIN dbo.Actions a
                    ON a.Id = aif.ActionId
                   AND a.IsActive = 1
                WHERE ISNULL(r.IsActive, 1) = 1
                  AND TRY_CAST(rc.ClaimValue AS BIGINT) IS NOT NULL
                  AND (TRY_CAST(rc.ClaimValue AS BIGINT) & aif.ActionId) = aif.ActionId;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.Permissions;");

            migrationBuilder.DropTable(
                name: "ActionInFunctions");

            migrationBuilder.DropTable(
                name: "Actions");

            migrationBuilder.DropTable(
                name: "Functions");
        }
    }
}
