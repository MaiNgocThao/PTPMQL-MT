using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Controllers;

[Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.ClassesManage)]
public class ClassEnrollmentController(ApplicationDbContext context) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        ViewBag.EnrollmentError = TempData["EnrollmentError"];
        return View(await context.ClassEnrollments
            .AsNoTracking()
            .Include(enrollment => enrollment.CourseClass)
                .ThenInclude(courseClass => courseClass.Course)
            .Include(enrollment => enrollment.Student)
            .OrderBy(enrollment => enrollment.CourseClass.ClassCode)
            .ThenBy(enrollment => enrollment.StudentCode)
            .ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadOptionsAsync();
        return View(new ClassEnrollmentViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ClassEnrollmentViewModel model)
    {
        var courseClassExists = await context.CourseClasses
            .AnyAsync(item => item.ClassId == model.ClassId);
        var studentExists = await context.Students
            .AnyAsync(item => item.StudentCode == model.StudentCode);
        if (!courseClassExists)
        {
            ModelState.AddModelError(nameof(model.ClassId), "Lớp học phần không tồn tại.");
        }

        if (!studentExists)
        {
            ModelState.AddModelError(nameof(model.StudentCode), "Sinh viên không tồn tại.");
        }

        if (courseClassExists && studentExists &&
            await context.ClassEnrollments.AnyAsync(
                item => item.ClassId == model.ClassId &&
                        item.StudentCode == model.StudentCode))
        {
            ModelState.AddModelError(string.Empty, "Sinh viên đã được ghi danh vào lớp này.");
        }

        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync(model.ClassId, model.StudentCode);
            return View(model);
        }

        context.ClassEnrollments.Add(new ClassEnrollment
        {
            ClassId = model.ClassId,
            StudentCode = model.StudentCode
        });
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int classId, string studentCode)
    {
        var enrollment = await context.ClassEnrollments.FindAsync(classId, studentCode);
        if (enrollment == null)
        {
            return NotFound();
        }

        if (await context.StudentScores.AnyAsync(score =>
                score.ClassId == classId &&
                score.StudentCode == studentCode))
        {
            TempData["EnrollmentError"] =
                "Không thể bỏ ghi danh khi sinh viên đã có điểm trong lớp.";
            return RedirectToAction(nameof(Index));
        }

        context.ClassEnrollments.Remove(enrollment);
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadOptionsAsync(
        int? selectedClassId = null,
        string? selectedStudentCode = null)
    {
        ViewBag.Classes = new SelectList(
            await context.CourseClasses
                .AsNoTracking()
                .OrderBy(item => item.ClassCode)
                .ToListAsync(),
            nameof(CourseClass.ClassId),
            nameof(CourseClass.ClassCode),
            selectedClassId);
        ViewBag.Students = new SelectList(
            await context.Students
                .AsNoTracking()
                .OrderBy(item => item.StudentCode)
                .Select(item => new
                {
                    item.StudentCode,
                    Display = item.StudentCode + " - " + item.FullName
                })
                .ToListAsync(),
            nameof(Student.StudentCode),
            "Display",
            selectedStudentCode);
    }
}
