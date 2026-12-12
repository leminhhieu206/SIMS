using Microsoft.EntityFrameworkCore;
using SIMS.Application.DTOs;
using SIMS.Domain.Scheduling;
using SIMS.Persistence.Services;
namespace SIMS.Tests;

public partial class CourseSectionTests
{
    private static MeetingEditDto Meeting(string room, string start = "08:00", string end = "10:00", int day = 1) =>
        new() { Room = room, StartTime = start, EndTime = end, DayOfWeek = day };
    private static SectionScheduleDto Schedule(Guid id, params MeetingEditDto[] meetings) => new() { SectionId = id, Meetings = meetings.ToList() };
    private async Task Dates(Guid semesterId, DateTime? start = null, DateTime? end = null)
    {
        await using var db = _database.Open();
        var semester = await db.Semesters.FindAsync(semesterId);
        semester!.StartDate = start ?? new DateTime(2026,9,1);
        semester.EndDate = end ?? new DateTime(2026,12,31);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task TimetableRejectsRoomTeacherAndInternalConflictsButAllowsAdjacentSlots()
    {
        var a = await Scenario(); var b = await Scenario();
        await Dates(a.Section.SemesterId); await Dates(b.Section.SemesterId);
        var room = Guid.NewGuid().ToString("N");
        await using var db = _database.Open(); var service = new CourseSectionService(db);
        Assert.True((await service.SaveScheduleAsync(Schedule(a.Section.Id, Meeting(room)))).Success);
        Assert.False((await service.SaveScheduleAsync(Schedule(b.Section.Id, Meeting(room.ToUpperInvariant(), "09:00", "11:00")))).Success);
        Assert.False((await service.SaveScheduleAsync(Schedule(b.Section.Id, Meeting(room + "B"), Meeting(room + "C", "09:00", "11:00")))).Success);
        Assert.True((await service.SaveScheduleAsync(Schedule(b.Section.Id, Meeting(room, "10:00", "12:00")))).Success);
        // Different room, but reassigning the same teacher must be rejected when times overlap.
        Assert.True((await service.SaveScheduleAsync(Schedule(b.Section.Id, Meeting(room + "B")))).Success);
        var edit = (await service.GetAsync(b.Section.Id))!; edit.FacultyId = a.Faculty.Id;
        Assert.False((await service.SaveAsync(edit, false)).Success);
        Assert.Equal(b.Faculty.Id, (await service.GetAsync(b.Section.Id))!.FacultyId);
    }

    [Fact]
    public async Task RegistrationAndLaterScheduleEditsRespectStudentConflicts()
    {
        var a = await Scenario(); var b = await Scenario();
        await Dates(a.Section.SemesterId); await Dates(b.Section.SemesterId);
        var room = Guid.NewGuid().ToString("N");
        await using var db = _database.Open(); var service = new CourseSectionService(db);
        Assert.True((await service.SaveScheduleAsync(Schedule(a.Section.Id, Meeting(room)))).Success);
        Assert.True((await service.SaveScheduleAsync(Schedule(b.Section.Id, Meeting(room + "B")))).Success);
        Assert.True((await service.EnrollAsync(a.Student.UserId, a.Section.Id)).Success);
        Assert.False((await service.EnrollAsync(a.Student.UserId, b.Section.Id)).Success);
        Assert.True((await service.SaveScheduleAsync(Schedule(b.Section.Id, Meeting(room + "B", "10:00", "12:00")))).Success);
        Assert.True((await service.EnrollAsync(a.Student.UserId, b.Section.Id)).Success);
        Assert.False((await service.SaveScheduleAsync(Schedule(b.Section.Id, Meeting(room + "B")))).Success);
        Assert.Equal("10:00", (await service.GetAsync(b.Section.Id))!.Meetings.Single().StartTime);
    }

    [Fact]
    public async Task TimetableFiltersRoleWeekAndSemesterBoundary()
    {
        var a = await Scenario();
        await Dates(a.Section.SemesterId, new DateTime(2026,11,25), new DateTime(2026,12,1));
        await using var db = _database.Open(); var service = new CourseSectionService(db);
        var room = Guid.NewGuid().ToString("N");
        Assert.True((await service.SaveScheduleAsync(Schedule(a.Section.Id, Meeting(room), Meeting(room, day:7)))).Success);
        var week = new DateTime(2026,11,26);
        Assert.Empty((await service.TimetableAsync(week, a.Student.UserId, "Student")).Entries);
        Assert.True((await service.EnrollAsync(a.Student.UserId, a.Section.Id)).Success);
        var student = await service.TimetableAsync(week, a.Student.UserId, "Student");
        Assert.Equal(new DateTime(2026,11,23), student.WeekStart);
        Assert.Equal(new DateTime(2026,11,29), Assert.Single(student.Entries).Date);
        Assert.Single((await service.TimetableAsync(week, a.Faculty.UserId, "Faculty")).Entries);
        Assert.Empty((await service.TimetableAsync(week, "other-user", "Faculty")).Entries);
        Assert.Empty((await service.TimetableAsync(week, a.Student.UserId, "unknown")).Entries);
        Assert.Empty((await service.TimetableAsync(new DateTime(2026,12,7), a.Student.UserId, "Student")).Entries);
        Assert.Equal(new DateTime(2026,11,30), Assert.Single((await service.TimetableAsync(new DateTime(2026,11,30), a.Student.UserId, "Student")).Entries).Date);
    }

    [Fact]
    public async Task ConcurrentRoomBookingsCannotBothSucceed()
    {
        var a = await Scenario(); var b = await Scenario();
        await Dates(a.Section.SemesterId); await Dates(b.Section.SemesterId);
        var room = Guid.NewGuid().ToString("N");
        await using var first = _database.Open(); await using var second = _database.Open();
        var results = await Task.WhenAll(
            new CourseSectionService(first).SaveScheduleAsync(Schedule(a.Section.Id, Meeting(room))),
            new CourseSectionService(second).SaveScheduleAsync(Schedule(b.Section.Id, Meeting(room))));
        Assert.Single(results, r => r.Success);
    }

    [Fact]
    public async Task InvalidTimesDoNotReplaceSavedSchedule()
    {
        var a = await Scenario(); await Dates(a.Section.SemesterId);
        await using var db = _database.Open(); var service = new CourseSectionService(db);
        var room = Guid.NewGuid().ToString("N");
        Assert.True((await service.SaveScheduleAsync(Schedule(a.Section.Id, Meeting(room)))).Success);
        Assert.False((await service.SaveScheduleAsync(Schedule(a.Section.Id, Meeting(room, "12:00", "10:00")))).Success);
        Assert.False((await service.SaveScheduleAsync(Schedule(a.Section.Id, Meeting(room, "08:00", "24:00")))).Success);
        Assert.False((await service.SaveScheduleAsync(Schedule(a.Section.Id, Meeting("")))).Success);
        Assert.Equal("08:00", (await service.GetAsync(a.Section.Id))!.Meetings.Single().StartTime);
        Assert.True((await service.SaveScheduleAsync(Schedule(a.Section.Id))).Success);
        Assert.Empty((await service.GetAsync(a.Section.Id))!.Meetings);
    }
}

public class ScheduleRulesTests
{
    [Theory]
    [InlineData(1, 480, 600, 1, 540, 660, true)]
    [InlineData(1, 480, 600, 1, 600, 720, false)]
    [InlineData(1, 480, 600, 2, 480, 600, false)]
    public void WeeklyOverlapUsesHalfOpenTimeIntervals(int dayA,int startA,int endA,int dayB,int startB,int endB,bool expected)
    {
        Assert.Equal(expected, ScheduleRules.Overlaps(dayA,startA,endA,new(2026,9,1),new(2026,12,31),dayB,startB,endB,new(2026,9,1),new(2026,12,31)));
    }
    [Fact]
    public void OverlappingSemesterDatesMustActuallyContainTheMeetingWeekday()
    {
        Assert.False(ScheduleRules.Overlaps(1,480,600,new(2026,11,24),new(2026,11,26),1,480,600,new(2026,11,25),new(2026,11,27)));
        Assert.False(ScheduleRules.Overlaps(1,480,600,new(2026,1,1),new(2026,5,1),1,480,600,new(2026,9,1),new(2026,12,31)));
    }
}
