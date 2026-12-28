using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartTimetable.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RestoreAuditTriggers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // AddIdentity rebuilt audit_logs, which removed its triggers. The rebuild runs at the very end
            // of that migration, so the triggers can only be created again in a separate one.
            migrationBuilder.Sql(
                """
                CREATE TRIGGER trg_audit_update BEFORE UPDATE ON audit_logs
                BEGIN SELECT RAISE(ABORT, 'history is append-only'); END;
                """);
            migrationBuilder.Sql(
                """
                CREATE TRIGGER trg_audit_delete BEFORE DELETE ON audit_logs
                BEGIN SELECT RAISE(ABORT, 'history is append-only'); END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER trg_audit_update;");
            migrationBuilder.Sql("DROP TRIGGER trg_audit_delete;");
        }
    }
}
