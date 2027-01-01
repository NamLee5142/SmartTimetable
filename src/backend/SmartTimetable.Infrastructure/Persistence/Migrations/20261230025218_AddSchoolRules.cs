using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartTimetable.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSchoolRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "school_rules",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    semester_id = table.Column<long>(type: "INTEGER", nullable: false),
                    rule_code = table.Column<string>(type: "TEXT", nullable: false),
                    rule_type = table.Column<string>(type: "TEXT", nullable: false),
                    data_schema_version = table.Column<int>(type: "INTEGER", nullable: false),
                    rule_data = table.Column<string>(type: "TEXT", nullable: false),
                    weight = table.Column<int>(type: "INTEGER", nullable: true),
                    is_active = table.Column<bool>(type: "INTEGER", nullable: false),
                    created_by = table.Column<long>(type: "INTEGER", nullable: false),
                    created_at = table.Column<string>(type: "TEXT", nullable: false),
                    row_version = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_school_rules", x => x.id);
                    table.CheckConstraint("ck_school_rules_is_active", "is_active IN (0,1)");
                    table.CheckConstraint("ck_school_rules_soft_weight", "(rule_type = 'SOFT') = (weight IS NOT NULL)");
                    table.CheckConstraint("ck_school_rules_type", "rule_type IN ('HARD','SOFT')");
                    table.CheckConstraint("ck_school_rules_weight", "weight BETWEEN 1 AND 100");
                    table.ForeignKey(
                        name: "FK_school_rules_semesters_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semesters",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_school_rules_users_created_by",
                        column: x => x.created_by,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_school_rules_created_by",
                table: "school_rules",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "ux_school_rule_active",
                table: "school_rules",
                columns: new[] { "semester_id", "rule_code" },
                unique: true,
                filter: "is_active = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "school_rules");
        }
    }
}
