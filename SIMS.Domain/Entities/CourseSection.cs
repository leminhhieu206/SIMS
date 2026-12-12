namespace SIMS.Domain.Entities;

public class CourseSection : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public Guid CourseId { get; set; }
    public Guid SemesterId { get; set; }
    public Guid? FacultyId { get; set; }
    public int Capacity { get; set; } = 30;
    public bool IsOpen { get; set; }
    public Course Course { get; set; } = null!;
    public Semester Semester { get; set; } = null!;
    public Faculty? Faculty { get; set; }
    public ICollection<SectionMeeting> Meetings { get; set; } = new List<SectionMeeting>();
    public ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();
}
