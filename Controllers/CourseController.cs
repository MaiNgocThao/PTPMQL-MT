using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Controllers;

[Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.CoursesManage)]
public class CourseController(ApplicationDbContext context) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await context.Courses
            .AsNoTracking()
            .OrderBy(course => course.CourseCode)
            .ToListAsync());
    }

    [HttpGet]
    public IActionResult Create() => View(new Course());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("CourseCode,CourseName,Credits")] Course course)
    {
        course.CourseCode = course.CourseCode.Trim();
        course.CourseName = course.CourseName.Trim();
        if (await context.Courses.AnyAsync(
                item => item.CourseCode == course.CourseCode))
        {
            ModelState.AddModelError(nameof(course.CourseCode), "Mã môn học đã tồn tại.");
        }

        if (!ModelState.IsValid)
        {
            return View(course);
        }

        context.Courses.Add(course);
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var course = await context.Courses.FindAsync(id);
        return course == null ? NotFound() : View(course);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("CourseId,CourseCode,CourseName,Credits")] Course model)
    {
        if (id != model.CourseId)
        {
            return NotFound();
        }

        model.CourseCode = model.CourseCode.Trim();
        model.CourseName = model.CourseName.Trim();
        if (await context.Courses.AnyAsync(
                item => item.CourseCode == model.CourseCode &&
                        item.CourseId != model.CourseId))
        {
            ModelState.AddModelError(nameof(model.CourseCode), "Mã môn học đã tồn tại.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var course = await context.Courses.FindAsync(id);
        if (course == null)
        {
            return NotFound();
        }

        course.CourseCode = model.CourseCode;
        course.CourseName = model.CourseName;
        course.Credits = model.Credits;
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var course = await context.Courses.FindAsync(id);
        if (course == null)
        {
            return NotFound();
        }

        if (await context.CourseClasses.AnyAsync(item => item.CourseId == id))
        {
            TempData["CourseError"] = "Không thể xóa môn học đang có lớp học phần.";
            return RedirectToAction(nameof(Index));
        }

        context.Courses.Remove(course);
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
