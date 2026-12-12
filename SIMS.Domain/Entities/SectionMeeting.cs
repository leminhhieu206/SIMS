namespace SIMS.Domain.Entities;

// Weekly recurrence in local Vietnam time, bounded by the section's semester dates.
public class SectionMeeting
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SectionId { get; set; }
    public CourseSection Section { get; set; } = null!;
    public int DayOfWeek { get; set; } // ISO: Monday = 1, Sunday = 7
    public int StartMinute { get; set; }
    public int EndMinute { get; set; }
    public string Room { get; set; } = "";
}
