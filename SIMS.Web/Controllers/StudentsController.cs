using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using SIMS.Domain.Factories;
using SIMS.Infrastructure.Csv;
using SIMS.Persistence.Data;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Administrator")]
public class StudentsController : Controller
{
    private readonly IStudentService _studentService;
    private readonly UserFactory _studentFactory = new StudentFactory();
    private readonly UserManager<AppUser> _userManager;

    private readonly ApplicationDbContext _db;
    private readonly ILogger<StudentsController> _logger;

    public StudentsController(IStudentService studentService, UserManager<AppUser> userManager,
        ApplicationDbContext db, ILogger<StudentsController> logger)
    {
        _studentService = studentService;
        _userManager = userManager;
        _db = db;
        _logger = logger;
    }

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index()
    {
        var students = await _studentService.GetAllStudentsAsync();
        // Since Generic Repo doesn't include AppUser, let's map the names here for UI
        foreach(var student in students)
        {
            // Note: In a real enterprise app, we'd use a raw SQL query or custom repo method with Include to avoid N+1 queries.
            // But this works for our small demo.
            var appUser = _userManager.Users.FirstOrDefault(u => u.Email == student.StudentId + "@sims.com");
            if (appUser != null)
            {
                student.FirstName = appUser.FirstName;
                student.LastName = appUser.LastName;
                student.Email = appUser.Email ?? "";
            }
        }
        return View(students);
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ExportCsv()
    {
        var students = await _studentService.GetAllStudentsAsync();
        var rows = students.Select(student => new CsvStudent(student.StudentId,
            $"{student.FirstName} {student.LastName}".Trim(), student.DepartmentName,
            student.DateOfBirth.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)));
        return File(StudentCsvFileWriter.Write(rows), "text/csv; charset=utf-8", "Students.csv");
    }

    public async Task<IActionResult> Create()
    {
        ViewBag.Departments = new SelectList(await _studentService.GetDepartmentsAsync(), "Id", "Name");
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateStudentDto model)
    {
        var departments = await _studentService.GetDepartmentsAsync();
        if (model.DepartmentId == Guid.Empty || !departments.Any(d => d.Id == model.DepartmentId))
            ModelState.AddModelError(nameof(model.DepartmentId), "Vui lòng chọn khoa hợp lệ.");
        if (model.DateOfBirth == default || model.DateOfBirth.Date > DateTime.Today)
            ModelState.AddModelError(nameof(model.DateOfBirth), "Vui lòng nhập ngày sinh hợp lệ.");

        if (ModelState.IsValid)
        {
            model.StudentId = model.StudentId.Trim();
            if (await _db.Students.AnyAsync(s => s.StudentId == model.StudentId))
            {
                ModelState.AddModelError(nameof(model.StudentId), "Mã sinh viên đã tồn tại.");
            }
            else
            {
                try
                {
                    await using var transaction = await _db.Database.BeginTransactionAsync();
                    var newUser = _studentFactory.CreateUser(model.StudentId, model.FirstName, model.LastName);
                    var email = newUser.Email!;
                    var initialPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)) + "aA1!";
                    var result = await _userManager.CreateAsync(newUser, initialPassword);
                    if (result.Succeeded)
                        result = await _userManager.AddToRoleAsync(newUser, _studentFactory.Role);

                    if (!result.Succeeded)
                    {
                        foreach (var error in result.Errors)
                            ModelState.AddModelError(string.Empty, error.Description);
                    }
                    else
                    {
                        model.UserId = newUser.Id;
                        if (await _studentService.CreateStudentAsync(model))
                        {
                            await transaction.CommitAsync();
                            TempData["SuccessMessage"] = "Đã lưu sinh viên mới.";
                            TempData["NewStudentEmail"] = email;
                            TempData["NewStudentPassword"] = initialPassword;
                            return RedirectToAction(nameof(Index));
                        }
                        ModelState.AddModelError(string.Empty, "Không lưu được sinh viên. Vui lòng thử lại.");
                    }
                }
                catch (DbUpdateException ex)
                {
                    _logger.LogError(ex, "Student creation failed while saving to the database.");
                    ModelState.AddModelError(string.Empty, "Không lưu được sinh viên vào cơ sở dữ liệu.");
                }
            }
        }

        ViewBag.Departments = new SelectList(departments, "Id", "Name", model.DepartmentId);
        return View(model);
    }

    public async Task<IActionResult> Edit(Guid id)
    {
        var student = await _studentService.GetStudentByIdAsync(id);
        if (student == null) return NotFound();

        // Get AppUser for name
        var appUser = _userManager.Users.FirstOrDefault(u => u.Email == student.StudentId + "@sims.com");
        
        var model = new UpdateStudentDto
        {
            Id = student.Id,
            FirstName = appUser?.FirstName ?? "",
            LastName = appUser?.LastName ?? "",
            DateOfBirth = student.DateOfBirth,
            Address = student.Address,
            DepartmentId = student.DepartmentId
        };

        ViewBag.Departments = new SelectList(await _studentService.GetDepartmentsAsync(), "Id", "Name", model.DepartmentId);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, UpdateStudentDto model)
    {
        if (id != model.Id) return NotFound();

        if (ModelState.IsValid)
        {
            await _studentService.UpdateStudentAsync(model);

            // Update AppUser names
            var student = await _studentService.GetStudentByIdAsync(id);
            if (student != null)
            {
                var appUser = _userManager.Users.FirstOrDefault(u => u.Email == student.StudentId + "@sims.com");
                if (appUser != null)
                {
                    appUser.FirstName = model.FirstName;
                    appUser.LastName = model.LastName;
                    await _userManager.UpdateAsync(appUser);
                }
            }

            TempData["SuccessMessage"] = "Student updated successfully!";
            return RedirectToAction(nameof(Index));
        }

        ViewBag.Departments = new SelectList(await _studentService.GetDepartmentsAsync(), "Id", "Name", model.DepartmentId);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        var student = await _studentService.GetStudentByIdAsync(id);
        if (student != null)
        {
            // Delete Identity user
            var appUser = _userManager.Users.FirstOrDefault(u => u.Email == student.StudentId + "@sims.com");
            if (appUser != null)
            {
                await _userManager.DeleteAsync(appUser);
            }

            // Delete Student
            await _studentService.DeleteStudentAsync(id);
            TempData["SuccessMessage"] = "Student deleted successfully!";
        }
        return RedirectToAction(nameof(Index));
    }
}
