using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SIMS.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCourseSections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Enrollments_StudentId",
                table: "Enrollments");

            migrationBuilder.AddColumn<Guid>(
                name: "SectionId",
                table: "Enrollments",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "CourseSections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CourseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SemesterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FacultyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Capacity = table.Column<int>(type: "int", nullable: false),
                    IsOpen = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseSections", x => x.Id);
                    table.UniqueConstraint("AK_CourseSections_Id_CourseId_SemesterId", x => new { x.Id, x.CourseId, x.SemesterId });
                    table.CheckConstraint("CK_CourseSections_Capacity", "[Capacity] > 0 AND [Capacity] <= 1000");
                    table.ForeignKey(
                        name: "FK_CourseSections_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CourseSections_Faculties_FacultyId",
                        column: x => x.FacultyId,
                        principalTable: "Faculties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CourseSections_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Preserve every existing enrollment and grade. Stop rather than silently merge duplicates.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM Enrollments GROUP BY StudentId, CourseId, SemesterId HAVING COUNT(*) > 1)
                    THROW 51000, 'Duplicate legacy enrollments require review before migration.', 1;
                IF EXISTS (SELECT 1 FROM Enrollments GROUP BY CourseId, SemesterId HAVING COUNT(*) > 1000)
                    THROW 51001, 'A legacy course exceeds 1000 enrollments; split it before migration.', 1;
                INSERT INTO CourseSections (Id, Code, CourseId, SemesterId, FacultyId, Capacity, IsOpen, CreatedAt, IsDeleted)
                SELECT NEWID(), 'LEGACY-' + REPLACE(CONVERT(varchar(36), c.Id), '-', ''), e.CourseId, e.SemesterId,
                       f.Id, CASE WHEN COUNT(*) > 30 THEN COUNT(*) ELSE 30 END,
                       CASE WHEN sem.IsActive = 1 AND f.Id IS NOT NULL AND f.IsDeleted = 0 THEN 1 ELSE 0 END,
                       SYSUTCDATETIME(), 0
                FROM Enrollments e
                JOIN Courses c ON c.Id = e.CourseId
                JOIN Semesters sem ON sem.Id = e.SemesterId
                LEFT JOIN Faculties f ON f.Id = c.AssignedFacultyId
                GROUP BY e.CourseId, e.SemesterId, c.Id, f.Id, f.IsDeleted, sem.IsActive;
                UPDATE e SET SectionId = s.Id
                FROM Enrollments e JOIN CourseSections s ON s.CourseId = e.CourseId AND s.SemesterId = e.SemesterId;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_SectionId_CourseId_SemesterId",
                table: "Enrollments",
                columns: new[] { "SectionId", "CourseId", "SemesterId" });

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_StudentId_CourseId_SemesterId",
                table: "Enrollments",
                columns: new[] { "StudentId", "CourseId", "SemesterId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CourseSections_CourseId",
                table: "CourseSections",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseSections_FacultyId",
                table: "CourseSections",
                column: "FacultyId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseSections_SemesterId_Code",
                table: "CourseSections",
                columns: new[] { "SemesterId", "Code" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Enrollments_CourseSections_SectionId_CourseId_SemesterId",
                table: "Enrollments",
                columns: new[] { "SectionId", "CourseId", "SemesterId" },
                principalTable: "CourseSections",
                principalColumns: new[] { "Id", "CourseId", "SemesterId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Enrollments_CourseSections_SectionId_CourseId_SemesterId",
                table: "Enrollments");

            migrationBuilder.DropTable(
                name: "CourseSections");

            migrationBuilder.DropIndex(
                name: "IX_Enrollments_SectionId_CourseId_SemesterId",
                table: "Enrollments");

            migrationBuilder.DropIndex(
                name: "IX_Enrollments_StudentId_CourseId_SemesterId",
                table: "Enrollments");

            migrationBuilder.DropColumn(
                name: "SectionId",
                table: "Enrollments");

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_StudentId",
                table: "Enrollments",
                column: "StudentId");
        }
    }
}
