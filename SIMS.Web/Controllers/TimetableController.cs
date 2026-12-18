using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using SIMS.Persistence.Data;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Faculty,Administrator,Student")]
public class TimetableController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ITimetableService _service;

    public TimetableController(ApplicationDbContext context, ITimetableService service)
    {
        _context = context;
        _service = service;
    }

    public async Task<IActionResult> Index()
    {
        var query = _context.ClassSchedules
            .Include(s => s.Course)
            .Include(s => s.Semester)
            .AsQueryable();

        if (User.IsInRole("Student"))
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var student = await _context.Students.FirstOrDefaultAsync(s => s.UserId == userId);
            if (student == null) return View(new List<ClassSchedule>());

            query = query.Where(s => _context.Enrollments.Any(e =>
                e.StudentId == student.Id && e.CourseId == s.CourseId && e.SemesterId == s.SemesterId));
        }
        else if (User.IsInRole("Faculty"))
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var faculty = await _context.Faculties.FirstOrDefaultAsync(f => f.UserId == userId);
            if (faculty == null) return View(new List<ClassSchedule>());
            query = query.Where(s => s.Course != null && s.Course.AssignedFacultyId == faculty.Id);
        }

        var schedules = await query
            .OrderBy(s => s.DayOfWeek)
            .ThenBy(s => s.StartTime)
            .ToListAsync();

        return View(schedules);
    }

    [Authorize(Roles = "Faculty,Administrator")]
    public async Task<IActionResult> Create()
    {
        await LoadOptionsAsync();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Faculty,Administrator")]
    public async Task<IActionResult> Create(ClassSchedule model)
    {
        await ValidateScheduleAsync(model);
        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync(model.CourseId, model.SemesterId, model.DayOfWeek);
            return View(model);
        }

        if (!await _service.CreateAsync(model))
        {
            ModelState.AddModelError(string.Empty, "Could not save this timetable entry.");
            await LoadOptionsAsync(model.CourseId, model.SemesterId, model.DayOfWeek);
            return View(model);
        }
        TempData["SuccessMessage"] = "Timetable created successfully!";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Faculty,Administrator")]
    public async Task<IActionResult> Edit(Guid id)
    {
        var schedule = await _context.ClassSchedules.FirstOrDefaultAsync(s => s.Id == id);
        if (schedule == null) return NotFound();
        if (!await CanManageCourseAsync(schedule.CourseId)) return Forbid();

        await LoadOptionsAsync(schedule.CourseId, schedule.SemesterId, schedule.DayOfWeek);
        return View(schedule);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Faculty,Administrator")]
    public async Task<IActionResult> Edit(Guid id, ClassSchedule model)
    {
        if (id != model.Id) return NotFound();
        var existing = await _context.ClassSchedules.FirstOrDefaultAsync(s => s.Id == id);
        if (existing == null) return NotFound();
        if (!await CanManageCourseAsync(existing.CourseId) || !await CanManageCourseAsync(model.CourseId)) return Forbid();

        await ValidateScheduleAsync(model, id);
        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync(model.CourseId, model.SemesterId, model.DayOfWeek);
            return View(model);
        }

        if (!await _service.UpdateAsync(model)) return NotFound();

        TempData["SuccessMessage"] = "Timetable updated successfully!";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Faculty,Administrator")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var schedule = await _context.ClassSchedules.FirstOrDefaultAsync(s => s.Id == id);
        if (schedule == null) return NotFound();
        if (!await CanManageCourseAsync(schedule.CourseId)) return Forbid();

        if (await _service.DeleteAsync(id))
            TempData["SuccessMessage"] = "Timetable deleted successfully!";
        else
            TempData["ErrorMessage"] = "Could not delete this timetable entry.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> CanManageCourseAsync(Guid courseId)
    {
        if (User.IsInRole("Administrator")) return true;
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var faculty = await _context.Faculties.FirstOrDefaultAsync(f => f.UserId == userId);
        return faculty != null && await _context.Courses.AnyAsync(c => c.Id == courseId && c.AssignedFacultyId == faculty.Id);
    }

    private async Task ValidateScheduleAsync(ClassSchedule model, Guid? excludedId = null)
    {
        if (model.EndTime <= model.StartTime)
            ModelState.AddModelError(nameof(model.EndTime), "End time must be after start time.");
        if (model.DayOfWeek < 0 || model.DayOfWeek > 6)
            ModelState.AddModelError(nameof(model.DayOfWeek), "Select a valid day.");
        if (string.IsNullOrWhiteSpace(model.Room))
            ModelState.AddModelError(nameof(model.Room), "Room is required.");
        var courseExists = await _context.Courses.AnyAsync(c => c.Id == model.CourseId);
        if (!courseExists)
            ModelState.AddModelError(nameof(model.CourseId), "Select a valid course.");
        else if (!await CanManageCourseAsync(model.CourseId))
            ModelState.AddModelError(nameof(model.CourseId), "You can only manage schedules for your assigned courses.");
        if (!await _context.Semesters.AnyAsync(s => s.Id == model.SemesterId))
            ModelState.AddModelError(nameof(model.SemesterId), "Select a valid semester.");

        var overlap = await _context.ClassSchedules.AnyAsync(s =>
            s.Id != (excludedId ?? Guid.Empty) &&
            s.CourseId == model.CourseId && s.SemesterId == model.SemesterId &&
            s.DayOfWeek == model.DayOfWeek &&
            model.StartTime < s.EndTime && model.EndTime > s.StartTime);
        if (overlap)
            ModelState.AddModelError(string.Empty, "This course already has an overlapping schedule.");
    }

    private async Task LoadOptionsAsync(Guid? selectedCourse = null, Guid? selectedSemester = null, int? selectedDay = null)
    {
        var courses = _context.Courses.AsQueryable();
        if (!User.IsInRole("Administrator"))
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var faculty = await _context.Faculties.FirstOrDefaultAsync(f => f.UserId == userId);
            courses = courses.Where(c => faculty != null && c.AssignedFacultyId == faculty.Id);
        }

        ViewBag.Courses = new SelectList(await courses.OrderBy(c => c.Code).ToListAsync(), "Id", "Title", selectedCourse);
        ViewBag.Semesters = new SelectList(await _context.Semesters.OrderByDescending(s => s.StartDate).ToListAsync(), "Id", "Name", selectedSemester);
        ViewBag.Days = new SelectList(Enum.GetValues<DayOfWeek>().Select(d => new { Id = (int)d, Name = d.ToString() }), "Id", "Name", selectedDay);
    }
}
