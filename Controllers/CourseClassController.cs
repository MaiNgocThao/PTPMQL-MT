using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Controllers;

[Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.ClassesManage)]
public class CourseClassController(ApplicationDbContext context) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await context.CourseClasses
            .AsNoTracking()
            .Include(courseClass => courseClass.Course)
            .OrderBy(courseClass => courseClass.AcademicYear)
            .ThenBy(courseClass => courseClass.Semester)
            .ThenBy(courseClass => courseClass.ClassCode)
            .ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadCoursesAsync();
        return View(new CourseClass());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("ClassCode,CourseId,AcademicYear,Semester")] CourseClass courseClass)
    {
        courseClass.ClassCode = courseClass.ClassCode.Trim();
        courseClass.AcademicYear = courseClass.AcademicYear.Trim();
        if (!await context.Courses.AnyAsync(course => course.CourseId == courseClass.CourseId))
        {
            ModelState.AddModelError(nameof(courseClass.CourseId), "Môn học không tồn tại.");
        }

        if (await context.CourseClasses.AnyAsync(
                item => item.ClassCode == courseClass.ClassCode))
        {
            ModelState.AddModelError(nameof(courseClass.ClassCode), "Mã lớp đã tồn tại.");
        }

        if (!ModelState.IsValid)
        {
            await LoadCoursesAsync(courseClass.CourseId);
            return View(courseClass);
        }

        context.CourseClasses.Add(courseClass);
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

        var courseClass = await context.CourseClasses.FindAsync(id);
        if (courseClass == null)
        {
            return NotFound();
        }

        await LoadCoursesAsync(courseClass.CourseId);
        return View(courseClass);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("ClassId,ClassCode,CourseId,AcademicYear,Semester")] CourseClass model)
    {
        if (id != model.ClassId)
        {
            return NotFound();
        }

        model.ClassCode = model.ClassCode.Trim();
        model.AcademicYear = model.AcademicYear.Trim();
        if (!await context.Courses.AnyAsync(course => course.CourseId == model.CourseId))
        {
            ModelState.AddModelError(nameof(model.CourseId), "Môn học không tồn tại.");
        }

        if (await context.CourseClasses.AnyAsync(
                item => item.ClassCode == model.ClassCode &&
                        item.ClassId != model.ClassId))
        {
            ModelState.AddModelError(nameof(model.ClassCode), "Mã lớp đã tồn tại.");
        }

        if (!ModelState.IsValid)
        {
            await LoadCoursesAsync(model.CourseId);
            return View(model);
        }

        var courseClass = await context.CourseClasses.FindAsync(id);
        if (courseClass == null)
        {
            return NotFound();
        }

        courseClass.ClassCode = model.ClassCode;
        courseClass.CourseId = model.CourseId;
        courseClass.AcademicYear = model.AcademicYear;
        courseClass.Semester = model.Semester;
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var courseClass = await context.CourseClasses.FindAsync(id);
        if (courseClass == null)
        {
            return NotFound();
        }

        var hasDependents =
            await context.ClassEnrollments.AnyAsync(item => item.ClassId == id) ||
            await context.LecturerAssignments.AnyAsync(item => item.ClassId == id) ||
            await context.StudentScores.AnyAsync(item => item.ClassId == id) ||
            await context.ExamSchedules.AnyAsync(item => item.ClassId == id);
        if (hasDependents)
        {
            TempData["CourseClassError"] =
                "Không thể xóa lớp đang có sinh viên, giảng viên, điểm hoặc lịch thi.";
            return RedirectToAction(nameof(Index));
        }

        context.CourseClasses.Remove(courseClass);
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadCoursesAsync(int? selectedCourseId = null)
    {
        ViewBag.Courses = new SelectList(
            await context.Courses
                .AsNoTracking()
                .OrderBy(course => course.CourseCode)
                .ToListAsync(),
            nameof(Course.CourseId),
            nameof(Course.CourseName),
            selectedCourseId);
    }
}
