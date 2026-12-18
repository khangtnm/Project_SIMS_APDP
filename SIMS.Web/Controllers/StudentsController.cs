using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using SIMS.Persistence.Data;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Administrator")]
public class StudentsController : Controller
{
    private readonly IStudentService _studentService;
    private readonly UserManager<AppUser> _userManager;
    private readonly ApplicationDbContext _context;

    public StudentsController(IStudentService studentService, UserManager<AppUser> userManager, ApplicationDbContext context)
    {
        _studentService = studentService;
        _userManager = userManager;
        _context = context;
    }

    public async Task<IActionResult> Index(string? searchString, string? sortOrder)
    {
        // Search by student ID, first name, last name, email, or department.
        var query = _context.Students.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(searchString))
        {
            var keyword = searchString.Trim();
            query = query.Where(s =>
                s.StudentId.Contains(keyword) ||
                (s.User != null &&
                    ((s.User.FirstName ?? string.Empty).Contains(keyword) ||
                     (s.User.LastName ?? string.Empty).Contains(keyword) ||
                     ((s.User.LastName ?? string.Empty) + " " + (s.User.FirstName ?? string.Empty)).Contains(keyword) ||
                     (s.User.Email ?? string.Empty).Contains(keyword))) ||
                (s.Department != null && s.Department.Name.Contains(keyword)));
        }

        // CreatedAt comes from BaseEntity and is set when the student record is created.
        query = sortOrder == "oldest"
            ? query.OrderBy(s => s.CreatedAt)
            : query.OrderByDescending(s => s.CreatedAt);

        var students = await query
            .Select(s => new StudentDto
            {
                Id = s.Id,
                UserId = s.UserId,
                StudentId = s.StudentId,
                FirstName = s.User != null ? s.User.FirstName : string.Empty,
                LastName = s.User != null ? s.User.LastName : string.Empty,
                Email = s.User != null ? (s.User.Email ?? string.Empty) : string.Empty,
                DateOfBirth = s.DateOfBirth,
                Address = s.Address,
                DepartmentId = s.DepartmentId,
                DepartmentName = s.Department != null ? s.Department.Name : "N/A",
                CreatedAt = s.CreatedAt
            })
            .ToListAsync();

        ViewBag.SearchString = searchString;
        ViewBag.SortOrder = sortOrder == "oldest" ? "oldest" : "newest";
        return View(students);
    }

    public async Task<IActionResult> Create()
    {
        var departments = (await _studentService.GetDepartmentsAsync()).ToList();
        ViewBag.Departments = new SelectList(departments, "Id", "Name");
        ViewBag.GeneratedStudentId = await GenerateStudentIdAsync(departments.FirstOrDefault()?.Id ?? Guid.Empty);
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateStudentDto model)
    {
        // Student IDs are generated on the server; never trust a posted value.
        model.StudentId = await GenerateStudentIdAsync(model.DepartmentId);
        var email = (model.Email ?? string.Empty).Trim().ToLowerInvariant();
        var validDepartment = (await _studentService.GetDepartmentsAsync()).Any(d => d.Id == model.DepartmentId);
        if (!validDepartment)
            ModelState.AddModelError(nameof(model.DepartmentId), "Vui lòng chọn khoa hợp lệ.");
        if (!string.IsNullOrWhiteSpace(email) &&
            (await _userManager.FindByEmailAsync(email) != null || await _userManager.FindByNameAsync(email) != null))
            ModelState.AddModelError(nameof(model.Email), "Email này đã được sử dụng cho một tài khoản khác.");

        if (ModelState.IsValid)
        {
            // Create an account without a password. The student must set one separately.
            var newUser = new AppUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FirstName = model.FirstName,
                LastName = model.LastName
            };

            var result = await _userManager.CreateAsync(newUser);
            if (result.Succeeded)
            {
                var roleResult = await _userManager.AddToRoleAsync(newUser, "Student");
                if (!roleResult.Succeeded)
                {
                    await _userManager.DeleteAsync(newUser);
                    foreach (var error in roleResult.Errors)
                        ModelState.AddModelError(string.Empty, error.Description);
                }
                else
                {
                    // 2. Create Student Entity
                    model.UserId = newUser.Id;
                    var created = await _studentService.CreateStudentAsync(model);
                    if (created)
                    {
                        TempData["SuccessMessage"] = "Student created successfully!";
                        return RedirectToAction(nameof(Index));
                    }

                    await _userManager.DeleteAsync(newUser);
                    ModelState.AddModelError(string.Empty, "Không thể lưu hồ sơ sinh viên. Vui lòng kiểm tra dữ liệu và thử lại.");
                }
            }
            
            foreach(var error in result.Errors)
            {
                ModelState.AddModelError("", error.Description);
            }
        }
        
        ViewBag.Departments = new SelectList(await _studentService.GetDepartmentsAsync(), "Id", "Name", model.DepartmentId);
        ViewBag.GeneratedStudentId = model.StudentId;
        return View(model);
    }

    public async Task<IActionResult> Edit(Guid id)
    {
        var student = await _studentService.GetStudentByIdAsync(id);
        if (student == null) return NotFound();

        // Get AppUser for name
        var appUser = await _userManager.FindByIdAsync(student.UserId);
        
        var model = new UpdateStudentDto
        {
            Id = student.Id,
            Email = appUser?.Email ?? "",
            FirstName = appUser?.FirstName ?? "",
            LastName = appUser?.LastName ?? "",
            DateOfBirth = student.DateOfBirth,
            Address = student.Address,
            DepartmentId = student.DepartmentId
        };

        ViewBag.Departments = new SelectList(await _studentService.GetDepartmentsAsync(), "Id", "Name", model.DepartmentId);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, UpdateStudentDto model)
    {
        if (id != model.Id) return NotFound();

        var studentBeforeUpdate = await _studentService.GetStudentByIdAsync(id);
        if (studentBeforeUpdate == null) return NotFound();
        var submittedEmail = (model.Email ?? string.Empty).Trim();
        var existingEmailUser = string.IsNullOrWhiteSpace(submittedEmail)
            ? null
            : await _userManager.FindByEmailAsync(submittedEmail);
        if (existingEmailUser != null && existingEmailUser.Id != studentBeforeUpdate.UserId)
            ModelState.AddModelError(nameof(model.Email), "Email này đã được sử dụng cho tài khoản khác.");

        if (ModelState.IsValid)
        {
            var updated = await _studentService.UpdateStudentAsync(model);
            if (!updated)
            {
                ModelState.AddModelError(string.Empty, "Không thể cập nhật hồ sơ sinh viên.");
            }
            else
            {
                // Update the linked Identity account using its stable UserId.
                var student = await _studentService.GetStudentByIdAsync(id);
                if (student != null)
                {
                    var appUser = await _userManager.FindByIdAsync(student.UserId);
                    if (appUser != null)
                    {
                        var emailResult = await _userManager.SetEmailAsync(appUser, submittedEmail);
                        var userNameResult = emailResult.Succeeded
                            ? await _userManager.SetUserNameAsync(appUser, submittedEmail)
                            : emailResult;
                        if (!emailResult.Succeeded || !userNameResult.Succeeded)
                        {
                            foreach (var error in emailResult.Errors.Concat(userNameResult.Errors).Distinct())
                                ModelState.AddModelError(string.Empty, error.Description);
                        }
                        else
                        {
                            appUser.FirstName = model.FirstName;
                            appUser.LastName = model.LastName;
                            var profileResult = await _userManager.UpdateAsync(appUser);
                            if (!profileResult.Succeeded)
                                foreach (var error in profileResult.Errors)
                                    ModelState.AddModelError(string.Empty, error.Description);
                        }
                    }
                }

                if (!ModelState.IsValid)
                {
                    ViewBag.Departments = new SelectList(await _studentService.GetDepartmentsAsync(), "Id", "Name", model.DepartmentId);
                    return View(model);
                }

                TempData["SuccessMessage"] = "Student updated successfully!";
                return RedirectToAction(nameof(Index));
            }
        }

        ViewBag.Departments = new SelectList(await _studentService.GetDepartmentsAsync(), "Id", "Name", model.DepartmentId);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        var student = await _studentService.GetStudentByIdAsync(id);
        if (student == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy sinh viên cần xóa.";
            return RedirectToAction(nameof(Index));
        }

        // Remove the student and dependent academic/submission records first.
        var deleted = await _studentService.DeleteStudentAsync(id);
        if (!deleted)
        {
            TempData["ErrorMessage"] = "Không thể xóa hồ sơ sinh viên. Dữ liệu liên quan có thể đang bị ràng buộc.";
            return RedirectToAction(nameof(Index));
        }

        var appUser = await _userManager.FindByIdAsync(student.UserId);
        if (appUser != null)
        {
            var identityResult = await _userManager.DeleteAsync(appUser);
            if (!identityResult.Succeeded)
            {
                TempData["ErrorMessage"] = "Đã xóa hồ sơ nhưng chưa xóa được tài khoản: " +
                    string.Join("; ", identityResult.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(Index));
            }
        }

        TempData["SuccessMessage"] = "Đã xóa sinh viên và tài khoản liên kết.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<string> GenerateStudentIdAsync(Guid departmentId)
    {
        var departments = await _studentService.GetDepartmentsAsync();
        var departmentCode = departments.FirstOrDefault(d => d.Id == departmentId)?.Code;
        if (string.IsNullOrWhiteSpace(departmentCode)) departmentCode = "GEN";

        var datePart = DateTime.Today.ToString("ddMM");
        var prefix = $"SE{datePart}";
        var students = await _studentService.GetAllStudentsAsync();
        var usedNumbers = students
            .Select(s => s.StudentId)
            .Where(id => id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(id => id.Length >= prefix.Length + 3 && int.TryParse(id.Substring(prefix.Length, 3), out var number) ? number : 0)
            .ToHashSet();

        var next = 1;
        while (usedNumbers.Contains(next)) next++;
        return $"{prefix}{next:000}-{departmentCode.ToUpperInvariant()}";
    }
}
