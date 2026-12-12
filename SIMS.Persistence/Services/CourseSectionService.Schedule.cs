using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SIMS.Application.DTOs;
using SIMS.Domain.Entities;
using SIMS.Domain.Scheduling;

namespace SIMS.Persistence.Services;

public partial class CourseSectionService
{
    private static bool Overlap(SectionMeeting a, Semester semesterA, SectionMeeting b, Semester semesterB) =>
        ScheduleRules.Overlaps(a.DayOfWeek, a.StartMinute, a.EndMinute, semesterA.StartDate, semesterA.EndDate,
            b.DayOfWeek, b.StartMinute, b.EndMinute, semesterB.StartDate, semesterB.EndDate);

    private async Task<string?> ScheduleConflictAsync(Guid sectionId, Guid semesterId, Guid? facultyId, List<SectionMeeting> meetings)
    {
        if (meetings.Count == 0) return null;
        var semester = await _db.Semesters.SingleAsync(s => s.Id == semesterId);
        var studentIds = await _db.Enrollments.Where(e => e.SectionId == sectionId).Select(e => e.StudentId).ToListAsync();
        var studentSections = await _db.Enrollments.Where(e => studentIds.Contains(e.StudentId) && e.SectionId != sectionId)
            .Select(e => e.SectionId).Distinct().ToListAsync();
        var others = await Query().Where(s => s.Id != sectionId && !s.Semester.IsDeleted &&
            s.Semester.StartDate.Date <= semester.EndDate.Date && s.Semester.EndDate.Date >= semester.StartDate.Date).ToListAsync();
        foreach (var other in others)
        foreach (var existing in other.Meetings)
        foreach (var meeting in meetings)
        {
            if (!Overlap(meeting, semester, existing, other.Semester)) continue;
            if (string.Equals(meeting.Room, existing.Room, StringComparison.OrdinalIgnoreCase))
                return $"Phòng {meeting.Room} trùng lịch với lớp {other.Code} ({ScheduleRules.DayName(meeting.DayOfWeek)}).";
            if (facultyId.HasValue && other.FacultyId == facultyId)
                return $"Giảng viên trùng lịch với lớp {other.Code} ({ScheduleRules.DayName(meeting.DayOfWeek)}).";
            if (studentSections.Contains(other.Id))
                return $"Sinh viên trong lớp đã có lịch học lớp {other.Code} vào thời gian này.";
        }
        return null;
    }

    private async Task<string?> StudentScheduleConflictAsync(Guid studentId, CourseSection target)
    {
        if (target.Meetings.Count == 0) return null;
        var enrolledIds = await _db.Enrollments.Where(e => e.StudentId == studentId).Select(e => e.SectionId).ToListAsync();
        var others = await Query().Where(s => enrolledIds.Contains(s.Id)).ToListAsync();
        foreach (var other in others)
        foreach (var meeting in target.Meetings)
        foreach (var existing in other.Meetings)
            if (Overlap(meeting, target.Semester, existing, other.Semester))
                return $"Trùng thời khóa biểu với lớp {other.Code}: {ScheduleRules.DayName(meeting.DayOfWeek)}, {ScheduleRules.Time(existing.StartMinute)}–{ScheduleRules.Time(existing.EndMinute)}.";
        return null;
    }

    public Task<SectionResult> SaveScheduleAsync(SectionScheduleDto model) => WriteAsync(async () =>
    {
        var section = await _db.CourseSections.Include(s => s.Semester).Include(s => s.Meetings)
            .SingleOrDefaultAsync(s => s.Id == model.SectionId && !s.IsDeleted && !s.Course.IsDeleted);
        if (section == null) return SectionResult.Fail("Không tìm thấy lớp học phần.");
        if (model.Meetings == null || model.Meetings.Count > 20)
            return SectionResult.Fail("Mỗi lớp có tối đa 20 buổi học mỗi tuần.");
        if (section.Semester.IsDeleted || section.Semester.StartDate.Date > section.Semester.EndDate.Date)
            return SectionResult.Fail("Khoảng thời gian học kỳ không hợp lệ.");
        var meetings = new List<SectionMeeting>();
        foreach (var row in model.Meetings)
        {
            if (row.DayOfWeek is < 1 or > 7 || string.IsNullOrWhiteSpace(row.Room) || row.Room.Trim().Length > 50 ||
                !TimeSpan.TryParseExact(row.StartTime, @"hh\:mm", CultureInfo.InvariantCulture, out var start) ||
                !TimeSpan.TryParseExact(row.EndTime, @"hh\:mm", CultureInfo.InvariantCulture, out var end) || start >= end)
                return SectionResult.Fail("Kiểm tra thứ, phòng và giờ học. Giờ kết thúc phải sau giờ bắt đầu trong cùng ngày.");
            var meeting = new SectionMeeting { SectionId = section.Id, DayOfWeek = row.DayOfWeek,
                StartMinute = (int)start.TotalMinutes, EndMinute = (int)end.TotalMinutes, Room = row.Room.Trim().ToUpperInvariant() };
            if (meetings.Any(m => Overlap(m, section.Semester, meeting, section.Semester)))
                return SectionResult.Fail("Các buổi học của cùng một lớp không được chồng giờ.");
            meetings.Add(meeting);
        }
        var conflict = await ScheduleConflictAsync(section.Id, section.SemesterId, section.FacultyId, meetings);
        if (conflict != null) return SectionResult.Fail(conflict);
        _db.SectionMeetings.RemoveRange(section.Meetings);
        _db.SectionMeetings.AddRange(meetings);
        section.UpdatedAt = DateTime.UtcNow;
        return SectionResult.Ok(meetings.Count == 0 ? "Đã xóa lịch tuần của lớp." : "Đã lưu thời khóa biểu của lớp.");
    });

    public async Task<TimetableDto> TimetableAsync(DateTime week, string userId, string role)
    {
        var monday = ScheduleRules.Monday(week);
        var sunday = monday.AddDays(6);
        var result = new TimetableDto { WeekStart = monday };
        var query = Query().Where(s => !s.Semester.IsDeleted && s.Semester.StartDate.Date <= sunday && s.Semester.EndDate.Date >= monday);
        if (role == "Faculty") query = query.Where(s => s.Faculty != null && s.Faculty.UserId == userId);
        else if (role == "Student") query = query.Where(s => s.Enrollments.Any(e => e.Student != null && e.Student.UserId == userId));
        else if (role != "Administrator") return result;
        foreach (var item in await query.ToListAsync())
        {
            if (item.Meetings.Count == 0) result.UnscheduledSections.Add(new(item.Id, item.Code + " · " + item.Course.Title));
            foreach (var meeting in item.Meetings)
            {
                var date = monday.AddDays(meeting.DayOfWeek - 1);
                if (date < item.Semester.StartDate.Date || date > item.Semester.EndDate.Date) continue;
                var teacher = item.Faculty?.User;
                result.Entries.Add(new(item.Id, item.Code, item.Course.Title,
                    teacher == null ? "Chưa phân công" : $"{teacher.FirstName} {teacher.LastName}",
                    item.Semester.Name, date, meeting.StartMinute, meeting.EndMinute, meeting.Room));
            }
        }
        result.Entries = result.Entries.OrderBy(e => e.Date).ThenBy(e => e.StartMinute).ThenBy(e => e.SectionCode).ToList();
        return result;
    }
}
