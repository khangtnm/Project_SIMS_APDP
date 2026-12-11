using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SIMS.Domain.Entities;
using SIMS.Persistence.Data;

namespace SIMS.Web.Controllers;

[Authorize]
public class AssignmentsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<AppUser> _userManager;

    public AssignmentsController(
        ApplicationDbContext context,
        UserManager<AppUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var assignments = await _context.Assignments
            .Include(a => a.Course)
            .Include(a => a.Semester)
            .OrderBy(a => a.DueDate)
            .ToListAsync();

        return View(assignments);
    }

    [Authorize(Roles = "Faculty,Administrator")]
    public async Task<IActionResult> Create()
    {
        await LoadOptions();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Faculty,Administrator")]
    public async Task<IActionResult> Create(Assignment model)
    {
        if (model.DueDate <= DateTime.Now)
            ModelState.AddModelError(nameof(model.DueDate), "Due date must be in the future.");

        if (!ModelState.IsValid)
        {
            await LoadOptions();
            return View(model);
        }

        _context.Assignments.Add(model);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Assignment created successfully!";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Student")]
    public async Task<IActionResult> Submit(Guid id)
    {
        var assignment = await _context.Assignments
            .Include(a => a.Course)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (assignment == null) return NotFound();

        return View(assignment);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Student")]
    public async Task<IActionResult> Submit(Guid id, string submissionText)
    {
        var userId = _userManager.GetUserId(User);
        var student = await _context.Students
            .FirstOrDefaultAsync(s => s.UserId == userId);

        var assignment = await _context.Assignments
            .FirstOrDefaultAsync(a => a.Id == id);

        if (student == null || assignment == null) return NotFound();

        if (assignment.DueDate <= DateTime.Now)
        {
            ModelState.AddModelError("", "The submission deadline has passed.");
            return View(assignment);
        }

        if (string.IsNullOrWhiteSpace(submissionText))
        {
            ModelState.AddModelError("", "Submission content is required.");
            return View(assignment);
        }

        var submission = new AssignmentSubmission
        {
            AssignmentId = id,
            StudentId = student.Id,
            SubmissionText = submissionText,
            SubmittedAt = DateTime.UtcNow
        };

        _context.AssignmentSubmissions.Add(submission);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Assignment submitted successfully!";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadOptions()
    {
        ViewBag.Courses = await _context.Courses
            .Select(c => new { c.Id, c.Title })
            .ToListAsync();

        ViewBag.Semesters = await _context.Semesters
            .Select(s => new { s.Id, s.Name })
            .ToListAsync();
    }
}