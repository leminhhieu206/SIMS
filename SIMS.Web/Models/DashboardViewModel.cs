using SIMS.Application.DTOs;

namespace SIMS.Web.Models;

public class DashboardViewModel
{
    public int TotalStudents { get; set; }
    public int TotalCourses { get; set; }
    public int TotalFaculties { get; set; }
    public int TotalEnrollments { get; set; }
    public List<DepartmentSummary> Departments { get; set; } = new();
    public List<StudentDto> Students { get; set; } = new();
}

public record DepartmentSummary(string Name, int Count);
