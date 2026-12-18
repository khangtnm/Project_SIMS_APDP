using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using System.Security.Claims;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Faculty,Administrator")]
public class FacultyController : Controller
{
    private readonly IFacultyService _facultyService;

    public FacultyController(IFacultyService facultyService)
    {
        _facultyService = facultyService;
    }

    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null) return Unauthorized();

        var courses = await _facultyService.GetAssignedCoursesAsync(userId);
        return View(courses);
    }

    public async Task<IActionResult> CourseGrades(Guid id)
    {
        var course = await _facultyService.GetCourseByIdAsync(id);
        if (course == null) return NotFound();
        if (!await CanManageCourseAsync(id)) return Forbid();

        var grades = await _facultyService.GetCourseGradesAsync(id);
        
        ViewBag.CourseTitle = course.Title;
        ViewBag.CourseCode = course.Code;
        ViewBag.CourseId = course.Id;

        return View(grades);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveGrades(Guid courseId, List<CourseGradeUpdateDto> updates)
    {
        if (!await CanManageCourseAsync(courseId)) return Forbid();

        var allowedEnrollmentIds = (await _facultyService.GetCourseGradesAsync(courseId))
            .Select(g => g.EnrollmentId)
            .ToHashSet();
        if (updates.Any(update => !allowedEnrollmentIds.Contains(update.EnrollmentId))) return Forbid();

        if (updates.Any(update => update.Grade.HasValue && (update.Grade.Value < 0 || update.Grade.Value > 10)))
        {
            TempData["ErrorMessage"] = "Grades must be between 0 and 10.";
            return RedirectToAction(nameof(CourseGrades), new { id = courseId });
        }

        if (ModelState.IsValid)
        {
            await _facultyService.UpdateGradesAsync(updates);
            TempData["SuccessMessage"] = "Grades saved successfully!";
        }
        else
        {
            TempData["ErrorMessage"] = "Failed to save grades. Please check your inputs.";
        }

        return RedirectToAction(nameof(CourseGrades), new { id = courseId });
    }

    private async Task<bool> CanManageCourseAsync(Guid courseId)
    {
        if (User.IsInRole("Administrator")) return true;
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return false;
        var assignedCourses = await _facultyService.GetAssignedCoursesAsync(userId);
        return assignedCourses.Any(course => course.Id == courseId);
    }
}
