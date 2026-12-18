using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using SIMS.Persistence.Data;
using SIMS.Web.Models;
using System.Security.Claims;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Student,Faculty,Administrator")]
public class AcademicTranscriptController : Controller
{
    private readonly IStudentPortalService _studentPortalService;
    private readonly IFacultyService _facultyService;
    private readonly ApplicationDbContext _context;

    public AcademicTranscriptController(
        IStudentPortalService studentPortalService,
        IFacultyService facultyService,
        ApplicationDbContext context)
    {
        _studentPortalService = studentPortalService;
        _facultyService = facultyService;
        _context = context;
    }

    // Student: view personal transcript. Faculty/Administrator: open grade management.
    public async Task<IActionResult> Index()
    {
        if (User.IsInRole("Student"))
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

            var student = await _context.Students.FirstOrDefaultAsync(s => s.UserId == userId);
            if (student == null) return NotFound("Student profile not found.");

            var grades = (await _studentPortalService.GetMyGradesAsync(userId)).ToList();
            var records = await _context.AcademicRecords
                .Include(r => r.Semester)
                .Where(r => r.StudentId == student.Id)
                .OrderByDescending(r => r.Semester!.StartDate)
                .ToListAsync();

            var latestRecord = records.FirstOrDefault();
            var graded = grades.Where(g => g.Grade.HasValue).ToList();
            var gradedCredits = graded.Sum(g => g.Credits);
            var calculatedCpa = gradedCredits > 0
                ? graded.Sum(g => g.Grade!.Value * g.Credits) / gradedCredits
                : (double?)null;

            return View("StudentIndex", new AcademicTranscriptViewModel
            {
                Grades = grades,
                AcademicRecords = records,
                GPA = latestRecord?.GPA,
                CPA = latestRecord?.CPA ?? calculatedCpa,
                AcademicStatus = latestRecord?.AcademicStatus ?? "Not available",
                UsesStoredAcademicRecord = latestRecord != null
            });
        }

        if (User.IsInRole("Administrator"))
        {
            var courses = await _context.Courses.OrderBy(c => c.Code).ToListAsync();
            return View("FacultyIndex", courses);
        }

        var facultyId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(facultyId)) return Unauthorized();
        var assignedCourses = await _facultyService.GetAssignedCoursesAsync(facultyId);
        return View("FacultyIndex", assignedCourses);
    }

    public async Task<IActionResult> CourseGrades(Guid id)
    {
        if (User.IsInRole("Student")) return Forbid();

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
        if (User.IsInRole("Student") || !await CanManageCourseAsync(courseId)) return Forbid();

        var allowedEnrollmentIds = (await _facultyService.GetCourseGradesAsync(courseId))
            .Select(g => g.EnrollmentId)
            .ToHashSet();
        if (updates.Any(update => !allowedEnrollmentIds.Contains(update.EnrollmentId))) return Forbid();
        if (updates.Any(update => update.Grade.HasValue && (update.Grade.Value < 0 || update.Grade.Value > 10)))
        {
            TempData["ErrorMessage"] = "Grades must be between 0 and 10.";
            return RedirectToAction(nameof(CourseGrades), new { id = courseId });
        }

        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please check the submitted grade values.";
            return RedirectToAction(nameof(CourseGrades), new { id = courseId });
        }

        await _facultyService.UpdateGradesAsync(updates);
        TempData["SuccessMessage"] = "Transcript grades saved successfully.";
        return RedirectToAction(nameof(CourseGrades), new { id = courseId });
    }

    private async Task<bool> CanManageCourseAsync(Guid courseId)
    {
        if (User.IsInRole("Administrator"))
            return await _context.Courses.AnyAsync(c => c.Id == courseId);

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return false;
        var assignedCourses = await _facultyService.GetAssignedCoursesAsync(userId);
        return assignedCourses.Any(course => course.Id == courseId);
    }
}
