using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Interfaces;
using System.Security.Claims;
namespace SIMS.Web.Controllers;

[Authorize(Roles = "Administrator,Faculty,Student")]
public class TimetableController : Controller
{
    private readonly ICourseSectionService _sections;
    public TimetableController(ICourseSectionService sections) => _sections = sections;
    public async Task<IActionResult> Index(DateTime? week)
    {
        if (!ModelState.IsValid || (week.HasValue && (week.Value.Year < 2000 || week.Value.Year > 2100))) return BadRequest("Ngày xem lịch phải nằm trong năm 2000–2100.");
        var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;
        var role = User.IsInRole("Administrator") ? "Administrator" : User.IsInRole("Faculty") ? "Faculty" : "Student";
        ViewBag.Today = today;
        return View(await _sections.TimetableAsync(week ?? today, User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "", role));
    }
}
