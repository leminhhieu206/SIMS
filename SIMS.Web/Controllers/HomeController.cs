using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;
using SIMS.Web.Models;

namespace SIMS.Web.Controllers;

public class HomeController : Controller
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IStudentService _students;

    public HomeController(IUnitOfWork unitOfWork, IStudentService students)
    {
        _unitOfWork = unitOfWork;
        _students = students;
    }

    public async Task<IActionResult> Index()
    {
        var model = new DashboardViewModel();
        // Student directory and school-wide statistics are for administrators only.
        if (User.IsInRole("Administrator"))
        {
            model.Students = (await _students.GetAllStudentsAsync()).OrderBy(s => s.StudentId).ToList();
            model.TotalStudents = model.Students.Count;
            model.TotalCourses = (await _unitOfWork.Repository<Course>().GetAllAsync()).Count();
            model.TotalFaculties = (await _unitOfWork.Repository<Faculty>().GetAllAsync()).Count();
            model.TotalEnrollments = (await _unitOfWork.Repository<Enrollment>().GetAllAsync()).Count();
            model.Departments = model.Students.GroupBy(s => s.DepartmentName)
                .Select(g => new DepartmentSummary(string.IsNullOrWhiteSpace(g.Key) ? "Chưa phân khoa" : g.Key, g.Count()))
                .OrderByDescending(d => d.Count).ToList();
        }
        return View(model);
    }
}
