using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using System.Security.Claims;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Student")]
public class StudentPortalController : Controller
{
    private readonly IStudentPortalService _studentPortalService;
    private readonly UserManager<AppUser> _userManager;
    private readonly ICourseSectionService _sections;

    public StudentPortalController(IStudentPortalService studentPortalService, UserManager<AppUser> userManager, ICourseSectionService sections)
    {
        _studentPortalService = studentPortalService;
        _userManager = userManager;
        _sections = sections;
    }

    private string GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

    public async Task<IActionResult> Profile()
    {
        var profile = await _studentPortalService.GetMyProfileAsync(GetUserId());
        if (profile == null) return NotFound("Student profile not found.");

        var appUser = await _userManager.FindByIdAsync(GetUserId());
        if (appUser != null)
        {
            profile.FullName = $"{appUser.FirstName} {appUser.LastName}";
            profile.Email = appUser.Email ?? "";
        }

        return View(profile);
    }

    public async Task<IActionResult> Registration() => View(await _sections.ListAsync(studentUserId: GetUserId()));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(Guid sectionId)
    {
        var result = await _sections.EnrollAsync(GetUserId(), sectionId);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Registration));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Drop(Guid sectionId)
    {
        var result = await _sections.DropAsync(GetUserId(), sectionId);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Registration));
    }

    public async Task<IActionResult> MyGrades()
    {
        var grades = await _studentPortalService.GetMyGradesAsync(GetUserId());
        return View(grades);
    }
}
