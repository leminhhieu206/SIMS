using System.ComponentModel.DataAnnotations;
namespace SIMS.Application.DTOs;

public class SectionEditDto
{
    public Guid Id { get; set; }
    [Required(ErrorMessage = "Vui lòng nhập mã lớp."), StringLength(50)]
    [RegularExpression(@"[A-Za-z0-9_-]+", ErrorMessage = "Mã lớp chỉ gồm chữ không dấu, số, dấu - hoặc _.")]
    [Display(Name = "Mã lớp")]
    public string Code { get; set; } = "";
    [Display(Name = "Môn học")] public Guid CourseId { get; set; }
    [Display(Name = "Học kỳ")] public Guid SemesterId { get; set; }
    [Display(Name = "Giảng viên")] public Guid? FacultyId { get; set; }
    [Range(1, 1000, ErrorMessage = "Sĩ số tối đa từ 1 đến 1000."), Display(Name = "Sĩ số tối đa")]
    public int Capacity { get; set; } = 30;
    [Display(Name = "Mở đăng ký")] public bool IsOpen { get; set; }
}
public class SectionDto : SectionEditDto
{
    public List<MeetingEditDto> Meetings { get; set; } = new();
    public string CourseCode { get; set; } = "";
    public string CourseTitle { get; set; } = "";
    public string SemesterName { get; set; } = "";
    public string FacultyName { get; set; } = "Chưa phân công";
    public int Credits { get; set; }
    public int EnrolledCount { get; set; }
    public bool SemesterActive { get; set; }
    public bool IsEnrolled { get; set; }
    public bool HasGrade { get; set; }
    public bool HasOtherSection { get; set; }
    public bool CanRegister => IsOpen && SemesterActive && FacultyId.HasValue && EnrolledCount < Capacity && !IsEnrolled && !HasOtherSection;
}
public record SectionOption(Guid Id, string Name);
public record SectionOptions(List<SectionOption> Courses, List<SectionOption> Semesters, List<SectionOption> Faculties);
public record SectionResult(bool Success, string Message)
{
    public static SectionResult Ok(string message) => new(true, message);
    public static SectionResult Fail(string message) => new(false, message);
}
