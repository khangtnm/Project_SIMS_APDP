using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using SIMS.Persistence.Data;
using SIMS.Web.Models;
using System.Security.Claims;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Student")]
public class StudentPortalController : Controller
{
    private readonly IStudentPortalService _studentPortalService;
    private readonly UserManager<AppUser> _userManager;
    private readonly ApplicationDbContext _context;

    public StudentPortalController(IStudentPortalService studentPortalService, UserManager<AppUser> userManager, ApplicationDbContext context)
    {
        _studentPortalService = studentPortalService;
        _userManager = userManager;
        _context = context;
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

    public async Task<IActionResult> Registration()
    {
        var courses = await _studentPortalService.GetAvailableCoursesAsync(GetUserId());
        return View(courses);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(Guid courseId)
    {
        var success = await _studentPortalService.EnrollInCourseAsync(GetUserId(), courseId);
        if (success) TempData["SuccessMessage"] = "Đăng ký học phần thành công!";
        else TempData["ErrorMessage"] = "Đăng ký thất bại. Bạn có thể đã đăng ký môn này rồi.";
        
        return RedirectToAction(nameof(Registration));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Drop(Guid courseId)
    {
        var success = await _studentPortalService.DropCourseAsync(GetUserId(), courseId);
        if (success) TempData["SuccessMessage"] = "Hủy đăng ký học phần thành công!";
        else TempData["ErrorMessage"] = "Hủy thất bại. Không tìm thấy thông tin đăng ký.";
        
        return RedirectToAction(nameof(Registration));
    }

    public async Task<IActionResult> MyGrades()
    {
        var grades = await _studentPortalService.GetMyGradesAsync(GetUserId());
        return View(grades);
    }

    public async Task<IActionResult> Transcript()
    {
        var userId = GetUserId();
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
        var model = new AcademicTranscriptViewModel
        {
            Grades = grades,
            AcademicRecords = records,
            GPA = latestRecord?.GPA,
            CPA = latestRecord?.CPA ?? calculatedCpa,
            AcademicStatus = latestRecord?.AcademicStatus ?? "Not available",
            UsesStoredAcademicRecord = latestRecord != null
        };

        return View(model);
    }
}
