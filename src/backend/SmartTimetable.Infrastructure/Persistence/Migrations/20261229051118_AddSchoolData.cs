using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SmartTimetable.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSchoolData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "classes",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    school_year_id = table.Column<long>(type: "INTEGER", nullable: false),
                    name = table.Column<string>(type: "TEXT", nullable: false),
                    grade = table.Column<int>(type: "INTEGER", nullable: false),
                    is_active = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_classes", x => x.id);
                    table.CheckConstraint("ck_classes_is_active", "is_active IN (0,1)");
                    table.ForeignKey(
                        name: "FK_classes_school_years_school_year_id",
                        column: x => x.school_year_id,
                        principalTable: "school_years",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "room_types",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    name = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_room_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "rooms",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    code = table.Column<string>(type: "TEXT", nullable: false),
                    name = table.Column<string>(type: "TEXT", nullable: false),
                    room_type_id = table.Column<long>(type: "INTEGER", nullable: true),
                    is_active = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_rooms", x => x.id);
                    table.CheckConstraint("ck_rooms_is_active", "is_active IN (0,1)");
                    table.ForeignKey(
                        name: "FK_rooms_room_types_room_type_id",
                        column: x => x.room_type_id,
                        principalTable: "room_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "subjects",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    code = table.Column<string>(type: "TEXT", nullable: false),
                    name = table.Column<string>(type: "TEXT", nullable: false),
                    kind = table.Column<string>(type: "TEXT", nullable: false),
                    room_need = table.Column<string>(type: "TEXT", nullable: false),
                    room_type_id = table.Column<long>(type: "INTEGER", nullable: true),
                    is_active = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_subjects", x => x.id);
                    table.CheckConstraint("ck_subjects_is_active", "is_active IN (0,1)");
                    table.CheckConstraint("ck_subjects_kind", "kind IN ('ACADEMIC','ACTIVITY')");
                    table.CheckConstraint("ck_subjects_room_need", "room_need IN ('STANDARD','SPECIAL','NONE')");
                    table.CheckConstraint("ck_subjects_room_type", "(room_need = 'SPECIAL') = (room_type_id IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_subjects_room_types_room_type_id",
                        column: x => x.room_type_id,
                        principalTable: "room_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "teachers",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    code = table.Column<string>(type: "TEXT", nullable: false),
                    full_name = table.Column<string>(type: "TEXT", nullable: false),
                    subject_id = table.Column<long>(type: "INTEGER", nullable: false),
                    user_id = table.Column<long>(type: "INTEGER", nullable: true),
                    is_active = table.Column<bool>(type: "INTEGER", nullable: false),
                    row_version = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teachers", x => x.id);
                    table.CheckConstraint("ck_teachers_is_active", "is_active IN (0,1)");
                    table.ForeignKey(
                        name: "FK_teachers_subjects_subject_id",
                        column: x => x.subject_id,
                        principalTable: "subjects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_teachers_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "class_semesters",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    class_id = table.Column<long>(type: "INTEGER", nullable: false),
                    semester_id = table.Column<long>(type: "INTEGER", nullable: false),
                    homeroom_teacher_id = table.Column<long>(type: "INTEGER", nullable: true),
                    home_room_id = table.Column<long>(type: "INTEGER", nullable: true),
                    row_version = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_class_semesters", x => x.id);
                    table.UniqueConstraint("AK_class_semesters_id_semester_id", x => new { x.id, x.semester_id });
                    table.ForeignKey(
                        name: "FK_class_semesters_classes_class_id",
                        column: x => x.class_id,
                        principalTable: "classes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_class_semesters_rooms_home_room_id",
                        column: x => x.home_room_id,
                        principalTable: "rooms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_class_semesters_semesters_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semesters",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_class_semesters_teachers_homeroom_teacher_id",
                        column: x => x.homeroom_teacher_id,
                        principalTable: "teachers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "class_allowed_sessions",
                columns: table => new
                {
                    class_semester_id = table.Column<long>(type: "INTEGER", nullable: false),
                    day_session_id = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_class_allowed_sessions", x => new { x.class_semester_id, x.day_session_id });
                    table.ForeignKey(
                        name: "FK_class_allowed_sessions_class_semesters_class_semester_id",
                        column: x => x.class_semester_id,
                        principalTable: "class_semesters",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_class_allowed_sessions_day_sessions_day_session_id",
                        column: x => x.day_session_id,
                        principalTable: "day_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "subjects",
                columns: new[] { "id", "code", "is_active", "kind", "name", "room_need", "room_type_id" },
                values: new object[,]
                {
                    { 1L, "CHAOCO", true, "ACTIVITY", "Chào cờ", "NONE", null },
                    { 2L, "SHL", true, "ACTIVITY", "Sinh hoạt lớp", "STANDARD", null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_class_allowed_sessions_day_session_id",
                table: "class_allowed_sessions",
                column: "day_session_id");

            migrationBuilder.CreateIndex(
                name: "IX_class_semesters_home_room_id",
                table: "class_semesters",
                column: "home_room_id");

            migrationBuilder.CreateIndex(
                name: "IX_class_semesters_homeroom_teacher_id",
                table: "class_semesters",
                column: "homeroom_teacher_id");

            migrationBuilder.CreateIndex(
                name: "ux_class_semesters",
                table: "class_semesters",
                columns: new[] { "class_id", "semester_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_class_semesters_teacher",
                table: "class_semesters",
                columns: new[] { "semester_id", "homeroom_teacher_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_classes_name",
                table: "classes",
                columns: new[] { "school_year_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_room_types_name",
                table: "room_types",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_rooms_room_type_id",
                table: "rooms",
                column: "room_type_id");

            migrationBuilder.CreateIndex(
                name: "ux_rooms_code",
                table: "rooms",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_subjects_room_type_id",
                table: "subjects",
                column: "room_type_id");

            migrationBuilder.CreateIndex(
                name: "ux_subjects_code",
                table: "subjects",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_teachers_subject",
                table: "teachers",
                column: "subject_id");

            migrationBuilder.CreateIndex(
                name: "ux_teachers_code",
                table: "teachers",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_teachers_user",
                table: "teachers",
                column: "user_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "class_allowed_sessions");

            migrationBuilder.DropTable(
                name: "class_semesters");

            migrationBuilder.DropTable(
                name: "classes");

            migrationBuilder.DropTable(
                name: "rooms");

            migrationBuilder.DropTable(
                name: "teachers");

            migrationBuilder.DropTable(
                name: "subjects");

            migrationBuilder.DropTable(
                name: "room_types");
        }
    }
}
