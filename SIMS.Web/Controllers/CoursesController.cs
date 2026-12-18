using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;

namespace SIMS.Web.Controllers;

[Authorize(Roles = "Administrator")]
public class CoursesController : Controller
{
    private readonly ICourseService _courseService;

    public CoursesController(ICourseService courseService)
    {
        _courseService = courseService;
    }

    public async Task<IActionResult> Index()
    {
        var courses = await _courseService.GetAllCoursesAsync();
        return View(courses);
    }

    public async Task<IActionResult> Create()
    {
        ViewBag.Departments = new SelectList(await _courseService.GetDepartmentsAsync(), "Id", "Name");
        // In a real app we'd map Faculty names properly, but for demo we just show IDs or titles
        var faculties = await _courseService.GetFacultiesAsync();
        ViewBag.Faculties = new SelectList(faculties, "Id", "FacultyId");
        
        var courses = await _courseService.GetAllCoursesAsync();
        ViewBag.Prerequisites = new SelectList(courses, "Id", "Title");

        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateCourseDto model)
    {
        if (ModelState.IsValid)
        {
            if (await _courseService.CreateCourseAsync(model))
            {
                TempData["SuccessMessage"] = "Course created successfully!";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, "Không thể lưu khóa học.");
        }
        
        ViewBag.Departments = new SelectList(await _courseService.GetDepartmentsAsync(), "Id", "Name", model.DepartmentId);
        ViewBag.Faculties = new SelectList(await _courseService.GetFacultiesAsync(), "Id", "FacultyId", model.AssignedFacultyId);
        ViewBag.Prerequisites = new SelectList(await _courseService.GetAllCoursesAsync(), "Id", "Title", model.PrerequisiteCourseId);
        return View(model);
    }

    public async Task<IActionResult> Edit(Guid id)
    {
        var course = await _courseService.GetCourseByIdAsync(id);
        if (course == null) return NotFound();

        var model = new UpdateCourseDto
        {
            Id = course.Id,
            Title = course.Title,
            Description = course.Description,
            Credits = course.Credits,
            DepartmentId = course.DepartmentId,
            AssignedFacultyId = course.AssignedFacultyId,
            PrerequisiteCourseId = course.PrerequisiteCourseId
        };

        ViewBag.Departments = new SelectList(await _courseService.GetDepartmentsAsync(), "Id", "Name", model.DepartmentId);
        ViewBag.Faculties = new SelectList(await _courseService.GetFacultiesAsync(), "Id", "FacultyId", model.AssignedFacultyId);
        ViewBag.Prerequisites = new SelectList(await _courseService.GetAllCoursesAsync(), "Id", "Title", model.PrerequisiteCourseId);
        
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, UpdateCourseDto model)
    {
        if (id != model.Id) return NotFound();

        if (ModelState.IsValid)
        {
            if (await _courseService.UpdateCourseAsync(model))
            {
                TempData["SuccessMessage"] = "Course updated successfully!";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, "Không thể cập nhật khóa học.");
        }

        ViewBag.Departments = new SelectList(await _courseService.GetDepartmentsAsync(), "Id", "Name", model.DepartmentId);
        ViewBag.Faculties = new SelectList(await _courseService.GetFacultiesAsync(), "Id", "FacultyId", model.AssignedFacultyId);
        ViewBag.Prerequisites = new SelectList(await _courseService.GetAllCoursesAsync(), "Id", "Title", model.PrerequisiteCourseId);
        
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        if (await _courseService.DeleteCourseAsync(id))
            TempData["SuccessMessage"] = "Course deleted successfully!";
        else
            TempData["ErrorMessage"] = "Không thể xóa khóa học. Có thể khóa học đang được sử dụng.";
        return RedirectToAction(nameof(Index));
    }
}
