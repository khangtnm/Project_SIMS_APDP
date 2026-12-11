using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SIMS.Domain.Entities;
using SIMS.Persistence.Data;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Faculty,Administrator,Student")]
public class AssignmentsController : Controller
{
    private readonly ApplicationDbContext _context;

    public AssignmentsController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var query = _context.Assignments
            .Include(a => a.Course)
            .Include(a => a.Semester)
            .AsQueryable();

        if (User.IsInRole("Student"))
        {
            var student = await GetCurrentStudentAsync();
            if (student == null) return View(new List<Assignment>());
            var enrolledAssignmentIds = _context.Enrollments
                .Where(e => e.StudentId == student.Id)
                .Select(e => new { e.CourseId, e.SemesterId });
            query = query.Where(a => enrolledAssignmentIds.Any(e => e.CourseId == a.CourseId && e.SemesterId == a.SemesterId));
            var assignments = await query.OrderBy(a => a.DueDate).ToListAsync();
            ViewBag.SubmittedAssignmentIds = await _context.AssignmentSubmissions
                .Where(s => s.StudentId == student.Id && assignments.Select(a => a.Id).Contains(s.AssignmentId))
                .Select(s => s.AssignmentId).ToListAsync();
            return View(assignments);
        }

        if (User.IsInRole("Faculty"))
        {
            var faculty = await GetCurrentFacultyAsync();
            if (faculty == null) return View(new List<Assignment>());
            query = query.Where(a => a.Course != null && a.Course.AssignedFacultyId == faculty.Id);
        }

        return View(await query.OrderBy(a => a.DueDate).ToListAsync());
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
    public async Task<IActionResult> Create(Assignment model)
    {
        if (string.IsNullOrWhiteSpace(model.Title)) ModelState.AddModelError(nameof(model.Title), "Title is required.");
        if (model.DueDate <= DateTime.Now) ModelState.AddModelError(nameof(model.DueDate), "Due date must be in the future.");
        if (model.MaxScore <= 0 || model.MaxScore > 1000) ModelState.AddModelError(nameof(model.MaxScore), "Maximum score must be between 1 and 1000.");
        var courseExists = await _context.Courses.AnyAsync(c => c.Id == model.CourseId);
        if (!courseExists) ModelState.AddModelError(nameof(model.CourseId), "Select a valid course.");
        else if (!await CanManageCourseAsync(model.CourseId)) ModelState.AddModelError(nameof(model.CourseId), "You can only create assignments for your assigned courses.");
        if (!await _context.Semesters.AnyAsync(s => s.Id == model.SemesterId)) ModelState.AddModelError(nameof(model.SemesterId), "Select a valid semester.");

        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync(model.CourseId, model.SemesterId);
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
        var student = await GetCurrentStudentAsync();
        if (student == null) return NotFound();
        var assignment = await _context.Assignments.Include(a => a.Course).Include(a => a.Semester)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (assignment == null) return NotFound();
        if (!await IsEnrolledAsync(student.Id, assignment)) return Forbid();
        if (assignment.DueDate <= DateTime.Now) return BadRequest("The submission deadline has passed.");
        return View(assignment);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Student")]
    public async Task<IActionResult> Submit(Guid id, string submissionText)
    {
        var student = await GetCurrentStudentAsync();
        if (student == null) return NotFound();
        var assignment = await _context.Assignments.Include(a => a.Course).FirstOrDefaultAsync(a => a.Id == id);
        if (assignment == null) return NotFound();
        if (!await IsEnrolledAsync(student.Id, assignment)) return Forbid();
        if (assignment.DueDate <= DateTime.Now) ModelState.AddModelError(string.Empty, "The submission deadline has passed.");
        if (string.IsNullOrWhiteSpace(submissionText)) ModelState.AddModelError(nameof(submissionText), "Submission content is required.");
        if (submissionText?.Length > 10000) ModelState.AddModelError(nameof(submissionText), "Submission must be 10,000 characters or fewer.");

        if (!ModelState.IsValid) return View(assignment);

        var existing = await _context.AssignmentSubmissions
            .FirstOrDefaultAsync(s => s.AssignmentId == id && s.StudentId == student.Id);
        if (existing == null)
        {
            _context.AssignmentSubmissions.Add(new AssignmentSubmission
            {
                AssignmentId = id,
                StudentId = student.Id,
                SubmissionText = submissionText.Trim(),
                SubmittedAt = DateTime.UtcNow
            });
        }
        else
        {
            existing.SubmissionText = submissionText.Trim();
            existing.SubmittedAt = DateTime.UtcNow;
            existing.Score = null;
            existing.Feedback = string.Empty;
            existing.UpdatedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Assignment submitted successfully!";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Student")]
    public async Task<IActionResult> MySubmissions()
    {
        var student = await GetCurrentStudentAsync();
        if (student == null) return NotFound();

        var submissions = await _context.AssignmentSubmissions
            .Include(s => s.Assignment).ThenInclude(a => a!.Course)
            .Include(s => s.Assignment).ThenInclude(a => a!.Semester)
            .Where(s => s.StudentId == student.Id)
            .OrderByDescending(s => s.SubmittedAt)
            .ToListAsync();
        return View(submissions);
    }

    [Authorize(Roles = "Faculty,Administrator")]
    public async Task<IActionResult> Submissions(Guid id)
    {
        var assignment = await _context.Assignments.Include(a => a.Course).FirstOrDefaultAsync(a => a.Id == id);
        if (assignment == null) return NotFound();
        if (!await CanManageCourseAsync(assignment.CourseId)) return Forbid();

        ViewBag.Assignment = assignment;
        var submissions = await _context.AssignmentSubmissions
            .Include(s => s.Student).ThenInclude(s => s!.User)
            .Where(s => s.AssignmentId == id)
            .OrderBy(s => s.SubmittedAt)
            .ToListAsync();
        return View(submissions);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Faculty,Administrator")]
    public async Task<IActionResult> GradeSubmission(Guid id, double? score, string? feedback)
    {
        var submission = await _context.AssignmentSubmissions
            .Include(s => s.Assignment)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (submission == null || submission.Assignment == null) return NotFound();
        if (!await CanManageCourseAsync(submission.Assignment.CourseId)) return Forbid();
        if (!score.HasValue || score < 0 || score > submission.Assignment.MaxScore)
        {
            TempData["ErrorMessage"] = $"Score must be between 0 and {submission.Assignment.MaxScore}.";
            return RedirectToAction(nameof(Submissions), new { id = submission.AssignmentId });
        }

        submission.Score = score.Value;
        submission.Feedback = feedback?.Trim() ?? string.Empty;
        submission.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Submission graded successfully!";
        return RedirectToAction(nameof(Submissions), new { id = submission.AssignmentId });
    }

    private async Task<Student?> GetCurrentStudentAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return await _context.Students.FirstOrDefaultAsync(s => s.UserId == userId);
    }

    private async Task<Faculty?> GetCurrentFacultyAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return await _context.Faculties.FirstOrDefaultAsync(f => f.UserId == userId);
    }

    private async Task<bool> CanManageCourseAsync(Guid courseId)
    {
        if (User.IsInRole("Administrator")) return true;
        var faculty = await GetCurrentFacultyAsync();
        return faculty != null && await _context.Courses.AnyAsync(c => c.Id == courseId && c.AssignedFacultyId == faculty.Id);
    }

    private Task<bool> IsEnrolledAsync(Guid studentId, Assignment assignment)
    {
        return _context.Enrollments.AnyAsync(e => e.StudentId == studentId &&
            e.CourseId == assignment.CourseId && e.SemesterId == assignment.SemesterId);
    }

    private async Task LoadOptionsAsync(Guid? selectedCourse = null, Guid? selectedSemester = null)
    {
        var courses = _context.Courses.AsQueryable();
        if (!User.IsInRole("Administrator"))
        {
            var faculty = await GetCurrentFacultyAsync();
            courses = courses.Where(c => faculty != null && c.AssignedFacultyId == faculty.Id);
        }
        ViewBag.Courses = new SelectList(await courses.OrderBy(c => c.Code).ToListAsync(), "Id", "Title", selectedCourse);
        ViewBag.Semesters = new SelectList(await _context.Semesters.OrderByDescending(s => s.StartDate).ToListAsync(), "Id", "Name", selectedSemester);
    }
}
