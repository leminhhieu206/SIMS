using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using System.Security.Claims;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Faculty,Administrator")]
public class FacultyController : Controller
{
    private readonly ICourseSectionService _sections;
    public FacultyController(ICourseSectionService sections) => _sections = sections;
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    private bool IsAdmin => User.IsInRole("Administrator");

    public async Task<IActionResult> Index() => View(await _sections.ListAsync(facultyUserId: IsAdmin ? null : UserId));

    public async Task<IActionResult> CourseGrades(Guid id)
    {
        if (!await _sections.CanTeachAsync(id, UserId, IsAdmin)) return Forbid();
        var section = await _sections.GetAsync(id);
        if (section == null) return NotFound();
        ViewBag.CourseTitle = section.CourseTitle + " · " + section.SemesterName;
        ViewBag.CourseCode = section.Code;
        ViewBag.CourseId = section.Id;
        return View(await _sections.GradesAsync(id));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveGrades(Guid sectionId, List<CourseGradeUpdateDto> updates)
    {
        if (!await _sections.CanTeachAsync(sectionId, UserId, IsAdmin)) return Forbid();
        var result = ModelState.IsValid
            ? await _sections.SaveGradesAsync(sectionId, UserId, IsAdmin, updates)
            : SectionResult.Fail("Điểm không hợp lệ. Vui lòng nhập số từ 0 đến 10.");
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(CourseGrades), new { id = sectionId });
    }
}
