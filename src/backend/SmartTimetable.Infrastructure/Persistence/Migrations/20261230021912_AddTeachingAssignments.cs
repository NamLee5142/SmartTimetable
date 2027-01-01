using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartTimetable.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTeachingAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "teaching_assignments",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    semester_id = table.Column<long>(type: "INTEGER", nullable: false),
                    class_semester_id = table.Column<long>(type: "INTEGER", nullable: false),
                    subject_id = table.Column<long>(type: "INTEGER", nullable: false),
                    teacher_id = table.Column<long>(type: "INTEGER", nullable: false),
                    lessons_per_week = table.Column<int>(type: "INTEGER", nullable: false),
                    double_period_count = table.Column<int>(type: "INTEGER", nullable: true),
                    max_lessons_per_day = table.Column<int>(type: "INTEGER", nullable: true),
                    is_active = table.Column<bool>(type: "INTEGER", nullable: false),
                    row_version = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teaching_assignments", x => x.id);
                    table.CheckConstraint("ck_assignments_double", "double_period_count > 0");
                    table.CheckConstraint("ck_assignments_double_fits_day", "double_period_count IS NULL OR max_lessons_per_day IS NULL OR max_lessons_per_day >= 2");
                    table.CheckConstraint("ck_assignments_double_fits_week", "double_period_count IS NULL OR double_period_count * 2 <= lessons_per_week");
                    table.CheckConstraint("ck_assignments_is_active", "is_active IN (0,1)");
                    table.CheckConstraint("ck_assignments_lessons", "lessons_per_week > 0");
                    table.CheckConstraint("ck_assignments_max_per_day", "max_lessons_per_day > 0");
                    table.ForeignKey(
                        name: "FK_teaching_assignments_class_semesters_class_semester_id_semester_id",
                        columns: x => new { x.class_semester_id, x.semester_id },
                        principalTable: "class_semesters",
                        principalColumns: new[] { "id", "semester_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_teaching_assignments_semesters_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semesters",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_teaching_assignments_subjects_subject_id",
                        column: x => x.subject_id,
                        principalTable: "subjects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_teaching_assignments_teachers_teacher_id",
                        column: x => x.teacher_id,
                        principalTable: "teachers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_assignment_teacher",
                table: "teaching_assignments",
                columns: new[] { "semester_id", "teacher_id" });

            migrationBuilder.CreateIndex(
                name: "IX_teaching_assignments_class_semester_id_semester_id",
                table: "teaching_assignments",
                columns: new[] { "class_semester_id", "semester_id" });

            migrationBuilder.CreateIndex(
                name: "IX_teaching_assignments_subject_id",
                table: "teaching_assignments",
                column: "subject_id");

            migrationBuilder.CreateIndex(
                name: "IX_teaching_assignments_teacher_id",
                table: "teaching_assignments",
                column: "teacher_id");

            migrationBuilder.CreateIndex(
                name: "ux_assignment_active",
                table: "teaching_assignments",
                columns: new[] { "class_semester_id", "subject_id" },
                unique: true,
                filter: "is_active = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "teaching_assignments");
        }
    }
}
