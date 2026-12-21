using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SkipMaster.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "history_entries",
                columns: table => new
                {
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Day = table.Column<int>(type: "integer", nullable: false),
                    Subject = table.Column<int>(type: "integer", nullable: false),
                    Attended = table.Column<bool>(type: "boolean", nullable: false),
                    WasAsked = table.Column<bool>(type: "boolean", nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_history_entries", x => new { x.SessionId, x.Day, x.Subject });
                });

            migrationBuilder.CreateTable(
                name: "semester_sessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RandomSeed = table.Column<int>(type: "integer", nullable: false),
                    SemesterDays = table.Column<int>(type: "integer", nullable: false),
                    DaysPlayed = table.Column<int>(type: "integer", nullable: false),
                    TotalPleasure = table.Column<int>(type: "integer", nullable: false),
                    IsExpelled = table.Column<bool>(type: "boolean", nullable: false),
                    IsCompleted = table.Column<bool>(type: "boolean", nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_semester_sessions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "semester_days",
                columns: table => new
                {
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Day = table.Column<int>(type: "integer", nullable: false),
                    GainedToday = table.Column<int>(type: "integer", nullable: false),
                    TotalPleasure = table.Column<int>(type: "integer", nullable: false),
                    Expelled = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_semester_days", x => new { x.SessionId, x.Day });
                    table.ForeignKey(
                        name: "FK_semester_days_semester_sessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "semester_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "teacher_rules",
                columns: table => new
                {
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Subject = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    A = table.Column<int>(type: "integer", nullable: true),
                    B = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teacher_rules", x => new { x.SessionId, x.Subject });
                    table.ForeignKey(
                        name: "FK_teacher_rules_semester_sessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "semester_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "subject_days",
                columns: table => new
                {
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Day = table.Column<int>(type: "integer", nullable: false),
                    Subject = table.Column<int>(type: "integer", nullable: false),
                    Attended = table.Column<bool>(type: "boolean", nullable: false),
                    WasAsked = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_subject_days", x => new { x.SessionId, x.Day, x.Subject });
                    table.ForeignKey(
                        name: "FK_subject_days_semester_days_SessionId_Day",
                        columns: x => new { x.SessionId, x.Day },
                        principalTable: "semester_days",
                        principalColumns: new[] { "SessionId", "Day" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_history_entries_SessionId_Subject_Day",
                table: "history_entries",
                columns: new[] { "SessionId", "Subject", "Day" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "history_entries");

            migrationBuilder.DropTable(
                name: "subject_days");

            migrationBuilder.DropTable(
                name: "teacher_rules");

            migrationBuilder.DropTable(
                name: "semester_days");

            migrationBuilder.DropTable(
                name: "semester_sessions");
        }
    }
}
