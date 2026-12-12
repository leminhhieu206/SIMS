using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
namespace SIMS.Web.Controllers;

[Authorize(Roles = "Administrator")]
public class CourseSectionsController : Controller
{
    private readonly ICourseSectionService _sections;
    public CourseSectionsController(ICourseSectionService sections) => _sections = sections;
    public async Task<IActionResult> Index() => View(await _sections.ListAsync());
    [HttpGet]
    public async Task<IActionResult> Assign(Guid id)
    {
        var section = await _sections.GetAsync(id);
        if (section == null) return NotFound();
        ViewBag.Section = section;
        return View(await _sections.GradesAsync(id));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(Guid id, string? studentCode)
    {
        if (await _sections.GetAsync(id) == null) return NotFound();
        if (string.IsNullOrWhiteSpace(studentCode))
        {
            TempData["ErrorMessage"] = "Vui lòng nhập mã sinh viên.";
            return RedirectToAction(nameof(Assign), new { id });
        }
        var result = await _sections.AssignStudentAsync(studentCode.Trim(), id);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] =
            result.Success ? "Đã phân sinh viên vào lớp học phần." : result.Message;
        return RedirectToAction(nameof(Assign), new { id });
    }

    private async Task Options()
    {
        var options = await _sections.OptionsAsync();
        ViewBag.Courses = new SelectList(options.Courses, "Id", "Name");
        ViewBag.Semesters = new SelectList(options.Semesters, "Id", "Name");
        ViewBag.Faculties = new SelectList(options.Faculties, "Id", "Name");
    }
    public async Task<IActionResult> Create() { await Options(); return View("Edit", new SectionEditDto()); }
    public async Task<IActionResult> Edit(Guid id)
    {
        var model = await _sections.GetAsync(id);
        if (model == null) return NotFound();
        await Options();
        return View(model);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SectionEditDto model) => await Save(model, true);
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, SectionEditDto model)
    {
        if (id != model.Id || id == Guid.Empty) return BadRequest();
        return await Save(model, false);
    }
    private async Task<IActionResult> Save(SectionEditDto model, bool create)
    {
        if (create) model.Id = Guid.Empty;
        if (ModelState.IsValid)
        {
            var result = await _sections.SaveAsync(model, create);
            if (result.Success) { TempData["SuccessMessage"] = result.Message; return RedirectToAction(nameof(Index)); }
            ModelState.AddModelError("", result.Message);
        }
        await Options();
        return View("Edit", model);
    }
    public async Task<IActionResult> Schedule(Guid id)
    {
        var item = await _sections.GetAsync(id);
        if (item == null) return NotFound();
        ViewBag.Section = item;
        return View(new SectionScheduleDto { SectionId = id, Meetings = item.Meetings });
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Schedule(Guid id, SectionScheduleDto model)
    {
        if (id != model.SectionId) return BadRequest();
        var item = await _sections.GetAsync(id);
        if (item == null) return NotFound();
        if (ModelState.IsValid)
        {
            var result = await _sections.SaveScheduleAsync(model);
            if (result.Success) { TempData["SuccessMessage"] = result.Message; return RedirectToAction(nameof(Schedule), new { id }); }
            ModelState.AddModelError("", result.Message);
        }
        ViewBag.Section = item;
        return View(model);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _sections.DeleteAsync(id);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }
}
