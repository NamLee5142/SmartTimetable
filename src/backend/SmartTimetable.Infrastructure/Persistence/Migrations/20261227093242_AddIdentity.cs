using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SmartTimetable.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "permissions",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    code = table.Column<string>(type: "TEXT", nullable: false),
                    description = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_permissions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "roles",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    code = table.Column<string>(type: "TEXT", nullable: false),
                    name = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_roles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    username = table.Column<string>(type: "TEXT", nullable: false),
                    username_normalized = table.Column<string>(type: "TEXT", nullable: false),
                    password_hash = table.Column<string>(type: "TEXT", nullable: false),
                    display_name = table.Column<string>(type: "TEXT", nullable: false),
                    must_change_password = table.Column<bool>(type: "INTEGER", nullable: false),
                    security_stamp = table.Column<string>(type: "TEXT", nullable: false),
                    failed_login_count = table.Column<int>(type: "INTEGER", nullable: false),
                    lockout_until = table.Column<string>(type: "TEXT", nullable: true),
                    is_active = table.Column<bool>(type: "INTEGER", nullable: false),
                    created_at = table.Column<string>(type: "TEXT", nullable: false),
                    row_version = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.id);
                    table.CheckConstraint("ck_users_is_active", "is_active IN (0,1)");
                    table.CheckConstraint("ck_users_must_change_password", "must_change_password IN (0,1)");
                });

            migrationBuilder.CreateTable(
                name: "role_permissions",
                columns: table => new
                {
                    role_id = table.Column<long>(type: "INTEGER", nullable: false),
                    permission_id = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_permissions", x => new { x.role_id, x.permission_id });
                    table.ForeignKey(
                        name: "FK_role_permissions_permissions_permission_id",
                        column: x => x.permission_id,
                        principalTable: "permissions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_role_permissions_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "user_roles",
                columns: table => new
                {
                    user_id = table.Column<long>(type: "INTEGER", nullable: false),
                    role_id = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_roles", x => new { x.user_id, x.role_id });
                    table.ForeignKey(
                        name: "FK_user_roles_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_user_roles_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "permissions",
                columns: new[] { "id", "code", "description" },
                values: new object[,]
                {
                    { 1L, "academic.read", "Xem dữ liệu trường" },
                    { 2L, "academic.manage", "Quản lý dữ liệu trường" },
                    { 3L, "users.read", "Xem tài khoản" },
                    { 4L, "users.manage", "Quản lý tài khoản" },
                    { 5L, "teacher_requests.submit", "Gửi yêu cầu giáo viên" },
                    { 6L, "teacher_requests.read_own", "Xem yêu cầu giáo viên của mình" },
                    { 7L, "teacher_requests.read_all", "Xem mọi yêu cầu giáo viên" },
                    { 8L, "teacher_requests.review", "Xét yêu cầu giáo viên" },
                    { 9L, "constraints.read", "Xem ràng buộc xếp lịch" },
                    { 10L, "constraints.manage", "Quản lý ràng buộc xếp lịch" },
                    { 11L, "scheduling.read", "Xem các lần xếp lịch" },
                    { 12L, "scheduling.run", "Chạy xếp lịch" },
                    { 13L, "scheduling.cancel", "Hủy xếp lịch" },
                    { 14L, "timetable.read_published", "Xem thời khóa biểu đã công bố" },
                    { 15L, "timetable.read_preview", "Xem trước thời khóa biểu đã duyệt" },
                    { 16L, "timetable.read_all", "Xem mọi thời khóa biểu, kể cả bản nháp" },
                    { 17L, "timetable.edit_draft", "Sửa thời khóa biểu nháp" },
                    { 18L, "timetable.approve", "Duyệt thời khóa biểu" },
                    { 19L, "timetable.publish", "Công bố thời khóa biểu" },
                    { 20L, "reports.read", "Xem báo cáo" },
                    { 21L, "audit.read", "Xem nhật ký" },
                    { 22L, "system.configure", "Cấu hình hệ thống" },
                    { 23L, "backup.create", "Sao lưu dữ liệu" },
                    { 24L, "backup.restore", "Khôi phục dữ liệu" }
                });

            migrationBuilder.InsertData(
                table: "roles",
                columns: new[] { "id", "code", "name" },
                values: new object[,]
                {
                    { 1L, "TEACHER", "Giáo viên" },
                    { 2L, "ACADEMIC_MANAGER", "Giáo vụ" },
                    { 3L, "PRINCIPAL", "Hiệu trưởng" },
                    { 4L, "SYSTEM_ADMIN", "Quản trị hệ thống" }
                });

            migrationBuilder.InsertData(
                table: "role_permissions",
                columns: new[] { "permission_id", "role_id" },
                values: new object[,]
                {
                    { 5L, 1L },
                    { 6L, 1L },
                    { 14L, 1L },
                    { 15L, 1L },
                    { 1L, 2L },
                    { 2L, 2L },
                    { 7L, 2L },
                    { 8L, 2L },
                    { 9L, 2L },
                    { 10L, 2L },
                    { 11L, 2L },
                    { 12L, 2L },
                    { 13L, 2L },
                    { 14L, 2L },
                    { 15L, 2L },
                    { 16L, 2L },
                    { 17L, 2L },
                    { 18L, 2L },
                    { 19L, 2L },
                    { 20L, 2L },
                    { 21L, 2L },
                    { 14L, 3L },
                    { 20L, 3L },
                    { 3L, 4L },
                    { 4L, 4L },
                    { 22L, 4L },
                    { 23L, 4L },
                    { 24L, 4L }
                });

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_actor_user_id",
                table: "audit_logs",
                column: "actor_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_application_settings_updated_by",
                table: "application_settings",
                column: "updated_by");

            migrationBuilder.CreateIndex(
                name: "ux_permissions_code",
                table: "permissions",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_role_permissions_permission_id",
                table: "role_permissions",
                column: "permission_id");

            migrationBuilder.CreateIndex(
                name: "ux_roles_code",
                table: "roles",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_roles_role_id",
                table: "user_roles",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "ux_users_username",
                table: "users",
                column: "username_normalized",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_application_settings_users_updated_by",
                table: "application_settings",
                column: "updated_by",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_audit_logs_users_actor_user_id",
                table: "audit_logs",
                column: "actor_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_application_settings_users_updated_by",
                table: "application_settings");

            migrationBuilder.DropForeignKey(
                name: "FK_audit_logs_users_actor_user_id",
                table: "audit_logs");

            migrationBuilder.DropTable(
                name: "role_permissions");

            migrationBuilder.DropTable(
                name: "user_roles");

            migrationBuilder.DropTable(
                name: "permissions");

            migrationBuilder.DropTable(
                name: "roles");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropIndex(
                name: "IX_audit_logs_actor_user_id",
                table: "audit_logs");

            migrationBuilder.DropIndex(
                name: "IX_application_settings_updated_by",
                table: "application_settings");
        }
    }
}
