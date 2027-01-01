using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartTimetable.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSchoolCalendar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "school_years",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    name = table.Column<string>(type: "TEXT", nullable: false),
                    start_date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    end_date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    is_active = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_school_years", x => x.id);
                    table.CheckConstraint("ck_school_years_dates", "start_date < end_date");
                    table.CheckConstraint("ck_school_years_is_active", "is_active IN (0,1)");
                });

            migrationBuilder.CreateTable(
                name: "semesters",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    school_year_id = table.Column<long>(type: "INTEGER", nullable: false),
                    name = table.Column<string>(type: "TEXT", nullable: false),
                    start_date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    end_date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    classes_have_fixed_room = table.Column<bool>(type: "INTEGER", nullable: true),
                    timetable_visibility = table.Column<string>(type: "TEXT", nullable: false),
                    row_version = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_semesters", x => x.id);
                    table.CheckConstraint("ck_semesters_dates", "start_date < end_date");
                    table.CheckConstraint("ck_semesters_fixed_room", "classes_have_fixed_room IN (0,1)");
                    table.CheckConstraint("ck_semesters_visibility", "timetable_visibility IN ('SCHOOL','RELATED')");
                    table.ForeignKey(
                        name: "FK_semesters_school_years_school_year_id",
                        column: x => x.school_year_id,
                        principalTable: "school_years",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "day_sessions",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    semester_id = table.Column<long>(type: "INTEGER", nullable: false),
                    day_of_week = table.Column<int>(type: "INTEGER", nullable: false),
                    session = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_day_sessions", x => x.id);
                    table.CheckConstraint("ck_day_sessions_day", "day_of_week BETWEEN 1 AND 7");
                    table.CheckConstraint("ck_day_sessions_session", "session IN ('MORNING','AFTERNOON')");
                    table.ForeignKey(
                        name: "FK_day_sessions_semesters_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semesters",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "time_slots",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    day_session_id = table.Column<long>(type: "INTEGER", nullable: false),
                    period_index = table.Column<int>(type: "INTEGER", nullable: false),
                    start_time = table.Column<string>(type: "TEXT", nullable: false),
                    end_time = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_time_slots", x => x.id);
                    table.CheckConstraint("ck_time_slots_period", "period_index BETWEEN 1 AND 6");
                    table.CheckConstraint("ck_time_slots_times", "start_time < end_time");
                    table.ForeignKey(
                        name: "FK_time_slots_day_sessions_day_session_id",
                        column: x => x.day_session_id,
                        principalTable: "day_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ux_day_sessions",
                table: "day_sessions",
                columns: new[] { "semester_id", "day_of_week", "session" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_school_years_name",
                table: "school_years",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_semesters_name",
                table: "semesters",
                columns: new[] { "school_year_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_time_slots",
                table: "time_slots",
                columns: new[] { "day_session_id", "period_index" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "time_slots");

            migrationBuilder.DropTable(
                name: "day_sessions");

            migrationBuilder.DropTable(
                name: "semesters");

            migrationBuilder.DropTable(
                name: "school_years");
        }
    }
}
