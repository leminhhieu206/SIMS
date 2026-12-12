using System.ComponentModel.DataAnnotations;
using SIMS.Domain.Scheduling;
namespace SIMS.Application.DTOs;

public class MeetingEditDto
{
    [Range(1, 7)] public int DayOfWeek { get; set; } = 1;
    [Required] public string StartTime { get; set; } = "08:00";
    [Required] public string EndTime { get; set; } = "10:00";
    [Required, StringLength(50)] public string Room { get; set; } = "";
    public string Summary => $"{ScheduleRules.DayName(DayOfWeek)} · {StartTime}–{EndTime} · {Room}";
}
public class SectionScheduleDto
{
    public Guid SectionId { get; set; }
    public List<MeetingEditDto> Meetings { get; set; } = new();
}
public record TimetableEntry(Guid SectionId, string SectionCode, string CourseTitle, string FacultyName,
    string SemesterName, DateTime Date, int StartMinute, int EndMinute, string Room);
public class TimetableDto
{
    public DateTime WeekStart { get; set; }
    public List<TimetableEntry> Entries { get; set; } = new();
    public List<SectionOption> UnscheduledSections { get; set; } = new();
}
