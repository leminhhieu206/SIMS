using Microsoft.EntityFrameworkCore;
using SIMS.Persistence.Services;

namespace SIMS.Tests;

public partial class CourseSectionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AdminAssignmentChecksProgrammeBeforeSaving(bool sameProgramme)
    {
        var target = await Scenario();
        var student = sameProgramme ? target.Student : (await Scenario()).Student;
        await using var db = _database.Open();

        var result = await new CourseSectionService(db).AssignStudentAsync(student.StudentId, target.Section.Id);

        Assert.Equal(sameProgramme, result.Success);
        Assert.Equal(sameProgramme, await db.Enrollments.AnyAsync(e =>
            e.StudentId == student.Id && e.SectionId == target.Section.Id));
        if (!sameProgramme)
            Assert.Contains("chương trình đào tạo", result.Message);
    }
}
