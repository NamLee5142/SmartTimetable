using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartTimetable.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPinnedLessons : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "pinned_lessons",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    teaching_assignment_id = table.Column<long>(type: "INTEGER", nullable: false),
                    time_slot_id = table.Column<long>(type: "INTEGER", nullable: false),
                    room_id = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pinned_lessons", x => x.id);
                    table.ForeignKey(
                        name: "FK_pinned_lessons_rooms_room_id",
                        column: x => x.room_id,
                        principalTable: "rooms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_pinned_lessons_teaching_assignments_teaching_assignment_id",
                        column: x => x.teaching_assignment_id,
                        principalTable: "teaching_assignments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_pinned_lessons_time_slots_time_slot_id",
                        column: x => x.time_slot_id,
                        principalTable: "time_slots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_pinned_lessons_room_id",
                table: "pinned_lessons",
                column: "room_id");

            migrationBuilder.CreateIndex(
                name: "IX_pinned_lessons_time_slot_id",
                table: "pinned_lessons",
                column: "time_slot_id");

            migrationBuilder.CreateIndex(
                name: "ux_pinned_lessons",
                table: "pinned_lessons",
                columns: new[] { "teaching_assignment_id", "time_slot_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pinned_lessons");
        }
    }
}
