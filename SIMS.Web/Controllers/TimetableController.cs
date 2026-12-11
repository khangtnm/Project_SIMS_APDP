using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Faculty,Administrator")]
public class TimetableController : Controller
{
    private readonly ITimetableService _service;

    public TimetableController(ITimetableService service)
    {
        _service = service;
    }

    public async Task<IActionResult> Index()
    {
        var schedules = await _service.GetAllAsync();
        return View(schedules);
    }

    public async Task<IActionResult> Create()
    {
        await LoadOptions();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ClassSchedule model)
    {
        if (model.EndTime <= model.StartTime)
            ModelState.AddModelError(nameof(model.EndTime), "End time must be after start time.");

        if (!ModelState.IsValid)
        {
            await LoadOptions();
            return View(model);
        }

        await _service.CreateAsync(model);
        TempData["SuccessMessage"] = "Timetable created successfully!";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(Guid id)
    {
        var schedule = await _service.GetByIdAsync(id);
        if (schedule == null) return NotFound();

        await LoadOptions();
        return View(schedule);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, ClassSchedule model)
    {
        if (id != model.Id) return NotFound();

        if (model.EndTime <= model.StartTime)
            ModelState.AddModelError(nameof(model.EndTime), "End time must be after start time.");

        if (!ModelState.IsValid)
        {
            await LoadOptions();
            return View(model);
        }

        if (!await _service.UpdateAsync(model)) return NotFound();

        TempData["SuccessMessage"] = "Timetable updated successfully!";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _service.DeleteAsync(id);
        TempData["SuccessMessage"] = "Timetable deleted successfully!";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadOptions()
    {
        ViewBag.Courses = new SelectList(await _service.GetCoursesAsync(), "Id", "Title");
        ViewBag.Semesters = new SelectList(await _service.GetSemestersAsync(), "Id", "Name");
        ViewBag.Days = new SelectList(
            Enum.GetValues<DayOfWeek>()
                .Select(day => new { Id = (int)day, Name = day.ToString() }),
            "Id", "Name");
    }
}