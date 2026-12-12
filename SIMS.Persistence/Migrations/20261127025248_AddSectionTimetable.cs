using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SIMS.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSectionTimetable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SectionMeetings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DayOfWeek = table.Column<int>(type: "int", nullable: false),
                    StartMinute = table.Column<int>(type: "int", nullable: false),
                    EndMinute = table.Column<int>(type: "int", nullable: false),
                    Room = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SectionMeetings", x => x.Id);
                    table.CheckConstraint("CK_SectionMeetings_ValidTime", "[DayOfWeek] BETWEEN 1 AND 7 AND [StartMinute] >= 0 AND [EndMinute] <= 1439 AND [StartMinute] < [EndMinute]");
                    table.ForeignKey(
                        name: "FK_SectionMeetings_CourseSections_SectionId",
                        column: x => x.SectionId,
                        principalTable: "CourseSections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SectionMeetings_DayOfWeek_StartMinute_EndMinute",
                table: "SectionMeetings",
                columns: new[] { "DayOfWeek", "StartMinute", "EndMinute" });

            migrationBuilder.CreateIndex(
                name: "IX_SectionMeetings_SectionId",
                table: "SectionMeetings",
                column: "SectionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SectionMeetings");
        }
    }
}
