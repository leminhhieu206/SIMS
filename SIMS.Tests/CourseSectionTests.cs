using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SIMS.Application.DTOs;
using SIMS.Domain.Entities;
using SIMS.Persistence.Data;
using SIMS.Persistence.Services;

namespace SIMS.Tests;

// Uses a uniquely named, disposable LocalDB database, never the configured application DB.
public sealed class SectionDatabase : IAsyncLifetime
{
    private readonly string _database = "SIMS_SectionTests_" + Guid.NewGuid().ToString("N");
    public Guid LegacyEnrollmentId { get; } = Guid.NewGuid();
    public ApplicationDbContext Open() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseSqlServer($"Server=(localdb)\\MSSQLLocalDB;Database={_database};Trusted_Connection=True;TrustServerCertificate=True").Options);

    public async Task InitializeAsync()
    {
        await using var db = Open();
        await db.GetService<IMigrator>().MigrateAsync("20260731054834_InitialCreate");
        var department = Guid.NewGuid(); var course = Guid.NewGuid(); var student = Guid.NewGuid(); var semester = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO Departments (Id,Code,Name,Description,CreatedAt,IsDeleted) VALUES ({department},'OLD','Legacy','',SYSUTCDATETIME(),0)");
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO Courses (Id,Code,Title,Description,Credits,DepartmentId,CreatedAt,IsDeleted) VALUES ({course},'OLD101','Legacy course','',3,{department},SYSUTCDATETIME(),0)");
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO Semesters (Id,Name,StartDate,EndDate,IsActive,CreatedAt,IsDeleted) VALUES ({semester},'Legacy semester','2026-01-01','2026-05-31',0,SYSUTCDATETIME(),0)");
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO Students (Id,StudentId,DateOfBirth,Address,EnrollmentDate,DepartmentId,CreatedAt,IsDeleted) VALUES ({student},'OLD001','2002-01-01','',SYSUTCDATETIME(),{department},SYSUTCDATETIME(),0)");
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO Enrollments (Id,StudentId,CourseId,SemesterId,EnrollmentDate,Grade,CreatedAt,IsDeleted) VALUES ({LegacyEnrollmentId},{student},{course},{semester},'2026-02-01',8.5,SYSUTCDATETIME(),0)");
        await db.Database.MigrateAsync();
    }
    public async Task DisposeAsync()
    {
        if (!_database.StartsWith("SIMS_SectionTests_")) throw new InvalidOperationException("Not a test database.");
        await using var db = Open();
        await db.Database.EnsureDeletedAsync();
    }
}

[Trait("Category", "LocalDBIntegration")]
public partial class CourseSectionTests : IClassFixture<SectionDatabase>
{
    private readonly SectionDatabase _database;
    public CourseSectionTests(SectionDatabase database) => _database = database;

    private async Task<(CourseSection Section, Student Student, Faculty Faculty)> Scenario(int capacity = 2)
    {
        await using var db = _database.Open();
        var department = new Department { Code = Guid.NewGuid().ToString("N"), Name = "Test" };
        var studentUser = new AppUser { UserName = Guid.NewGuid().ToString("N"), FirstName = "Student", LastName = "Test" };
        var facultyUser = new AppUser { UserName = Guid.NewGuid().ToString("N"), FirstName = "Faculty", LastName = "Test" };
        var student = new Student { User = studentUser, UserId = studentUser.Id, Department = department, StudentId = Guid.NewGuid().ToString("N"), DateOfBirth = new DateTime(2002,1,1) };
        var faculty = new Faculty { User = facultyUser, UserId = facultyUser.Id, Department = department, FacultyId = Guid.NewGuid().ToString("N"), HireDate = DateTime.UtcNow };
        var course = new Course { Code = "TEST", Title = "Test course", Department = department, Credits = 3 };
        var semester = new Semester { Name = "Test", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddMonths(3), IsActive = true };
        var section = new CourseSection { Code = "TEST-01", Course = course, Semester = semester, Faculty = faculty, Capacity = capacity, IsOpen = true };
        db.AddRange(student, section);
        await db.SaveChangesAsync();
        return (section, student, faculty);
    }

    [Fact]
    public async Task MigrationPreservesExistingEnrollmentGradeAndDate()
    {
        await using var db = _database.Open();
        var enrollment = await db.Enrollments.Include(e => e.Section).SingleAsync(e => e.Id == _database.LegacyEnrollmentId);
        Assert.Equal(8.5, enrollment.Grade);
        Assert.Equal(new DateTime(2026,2,1), enrollment.EnrollmentDate);
        Assert.Equal(enrollment.CourseId, enrollment.Section.CourseId);
        Assert.Equal(enrollment.SemesterId, enrollment.Section.SemesterId);
        Assert.NotEqual(Guid.Empty, enrollment.SectionId);
    }

    [Fact]
    public async Task RegistrationRejectsDuplicateCourseAcrossSections()
    {
        var data = await Scenario();
        await using var db = _database.Open(); var service = new CourseSectionService(db);
        Assert.True((await service.EnrollAsync(data.Student.UserId, data.Section.Id)).Success);
        var other = new CourseSection { Code = "TEST-02", CourseId = data.Section.CourseId, SemesterId = data.Section.SemesterId, FacultyId = data.Faculty.Id, IsOpen = true };
        db.Add(other); await db.SaveChangesAsync();
        Assert.False((await service.EnrollAsync(data.Student.UserId, other.Id)).Success);
        Assert.Equal(1, await db.Enrollments.CountAsync(e => e.StudentId == data.Student.Id));
    }

    [Fact]
    public async Task ConcurrentRegistrationNeverExceedsCapacity()
    {
        var data = await Scenario(1); var otherData = await Scenario();
        await using var first = _database.Open(); await using var second = _database.Open();
        var results = await Task.WhenAll(new CourseSectionService(first).EnrollAsync(data.Student.UserId, data.Section.Id),
            new CourseSectionService(second).EnrollAsync(otherData.Student.UserId, data.Section.Id));
        Assert.Single(results, r => r.Success);
        await using var check = _database.Open();
        Assert.Equal(1, await check.Enrollments.CountAsync(e => e.SectionId == data.Section.Id));
    }

    [Fact]
    public async Task ClosedAndInactiveSectionsRejectRegistration()
    {
        var data = await Scenario();
        await using var db = _database.Open(); var service = new CourseSectionService(db);
        var section = await db.CourseSections.Include(s => s.Semester).SingleAsync(s => s.Id == data.Section.Id);
        section.IsOpen = false; await db.SaveChangesAsync();
        Assert.False((await service.EnrollAsync(data.Student.UserId, section.Id)).Success);
        section.IsOpen = true; section.Semester.IsActive = false; await db.SaveChangesAsync();
        Assert.False((await service.EnrollAsync(data.Student.UserId, section.Id)).Success);
    }

    [Fact]
    public async Task CannotShrinkBelowEnrollmentOrDeletePopulatedSection()
    {
        var data = await Scenario(); var other = await Scenario();
        await using var db = _database.Open(); var service = new CourseSectionService(db);
        Assert.True((await service.EnrollAsync(data.Student.UserId, data.Section.Id)).Success);
        Assert.True((await service.EnrollAsync(other.Student.UserId, data.Section.Id)).Success);
        var edit = (await service.GetAsync(data.Section.Id))!; edit.Capacity = 1;
        Assert.False((await service.SaveAsync(edit, false)).Success);
        Assert.False((await service.DeleteAsync(data.Section.Id)).Success);
        Assert.Equal(2, await db.Enrollments.CountAsync(e => e.SectionId == data.Section.Id));
    }

    [Fact]
    public async Task GradeUpdatesRequireAssignedFacultyAndRejectForeignEnrollmentAtomically()
    {
        var data = await Scenario(); var other = await Scenario();
        await using var db = _database.Open(); var service = new CourseSectionService(db);
        await service.EnrollAsync(data.Student.UserId, data.Section.Id);
        await service.EnrollAsync(other.Student.UserId, other.Section.Id);
        var grade = (await service.GradesAsync(data.Section.Id)).Single();
        var foreign = (await service.GradesAsync(other.Section.Id)).Single();
        var update = new CourseGradeUpdateDto { EnrollmentId = grade.EnrollmentId, Grade = 8 };
        Assert.False(await service.CanTeachAsync(data.Section.Id, other.Faculty.UserId, false));
        Assert.False((await service.SaveGradesAsync(data.Section.Id, other.Faculty.UserId, false, new() { update })).Success);
        Assert.False((await service.SaveGradesAsync(data.Section.Id, data.Faculty.UserId, false,
            new() { update, new() { EnrollmentId = foreign.EnrollmentId, Grade = 9 } })).Success);
        Assert.Null((await service.GradesAsync(data.Section.Id)).Single().Grade);
        update.Grade = 11;
        Assert.False((await service.SaveGradesAsync(data.Section.Id, data.Faculty.UserId, false, new() { update })).Success);
        update.Grade = 8;
        Assert.True((await service.SaveGradesAsync(data.Section.Id, data.Faculty.UserId, false, new() { update })).Success);
        Assert.False((await service.DropAsync(data.Student.UserId, data.Section.Id)).Success);
    }

    [Fact]
    public async Task StudentCannotDropAnotherStudentsEnrollmentAndValidDropFreesSeat()
    {
        var data = await Scenario(1); var other = await Scenario();
        await using var db = _database.Open(); var service = new CourseSectionService(db);
        await service.EnrollAsync(data.Student.UserId, data.Section.Id);
        Assert.False((await service.DropAsync(other.Student.UserId, data.Section.Id)).Success);
        Assert.True((await service.DropAsync(data.Student.UserId, data.Section.Id)).Success);
        Assert.True((await service.EnrollAsync(other.Student.UserId, data.Section.Id)).Success);
    }

    [Fact]
    public async Task AdminCanCreateEditAndDeleteAnEmptySection()
    {
        var data = await Scenario();
        await using var db = _database.Open(); var service = new CourseSectionService(db);
        var model = new SectionEditDto { Code = "NEW-01", CourseId = data.Section.CourseId, SemesterId = data.Section.SemesterId, Capacity = 35, IsOpen = true };
        Assert.False((await service.SaveAsync(model, true)).Success); // missing faculty
        model.FacultyId = data.Faculty.Id;
        Assert.True((await service.SaveAsync(model, true)).Success);
        var created = await db.CourseSections.SingleAsync(s => s.Code == "NEW-01" && s.SemesterId == model.SemesterId);
        Assert.False((await service.SaveAsync(model, true)).Success); // duplicate code
        var edit = (await service.GetAsync(created.Id))!; edit.Capacity = 40; edit.IsOpen = false;
        Assert.True((await service.SaveAsync(edit, false)).Success);
        Assert.Equal(40, (await service.GetAsync(created.Id))!.Capacity);
        Assert.True((await service.DeleteAsync(created.Id)).Success);
    }
}

