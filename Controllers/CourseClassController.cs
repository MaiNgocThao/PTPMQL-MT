using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Controllers;

[Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.ClassesManage)]
public class CourseClassController(ApplicationDbContext context) : AcademicAjaxController
{
    [HttpGet]
    public async Task<IActionResult> Index(
        string? searchTerm,
        int page = 1,
        int pageSize = 10)
    {
        page = Math.Max(page, 1);
        pageSize = pageSize is 5 or 10 or 20 or 50 ? pageSize : 10;
        searchTerm = searchTerm?.Trim();
        var query = context.CourseClasses
            .AsNoTracking()
            .Include(courseClass => courseClass.Course)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var pattern = SearchPattern(searchTerm);
            query = query.Where(courseClass =>
                EF.Functions.Like(courseClass.ClassCode, pattern, "\\") ||
                EF.Functions.Like(courseClass.AcademicYear, pattern, "\\") ||
                EF.Functions.Like(courseClass.Course.CourseCode, pattern, "\\") ||
                EF.Functions.Like(courseClass.Course.CourseName, pattern, "\\"));
        }

        var totalCount = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        page = totalPages == 0 ? 1 : Math.Min(page, totalPages);
        var model = new PagedListViewModel<CourseClass>
        {
            Items = await query.OrderBy(courseClass => courseClass.AcademicYear)
                .ThenBy(courseClass => courseClass.Semester)
                .ThenBy(courseClass => courseClass.ClassCode)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(),
            SearchTerm = searchTerm,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
        return IsAjaxRequest ? PartialView("_List", model) : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadCoursesAsync();
        var model = new CourseClass();
        return IsAjaxRequest ? PartialView("_FormModal", model) : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var courseClass = await context.CourseClasses
            .AsNoTracking()
            .Include(item => item.Course)
            .FirstOrDefaultAsync(item => item.ClassId == id);
        return courseClass == null
            ? NotFound()
            : PartialView("_DetailsModal", courseClass);
    }

    [HttpGet, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmation(int id)
    {
        var courseClass = await context.CourseClasses
            .AsNoTracking()
            .Include(item => item.Course)
            .FirstOrDefaultAsync(item => item.ClassId == id);
        return courseClass == null
            ? NotFound()
            : PartialView("_DeleteModal", courseClass);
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
            return InvalidForm(courseClass);
        }

        context.CourseClasses.Add(courseClass);
        await context.SaveChangesAsync();
        return SaveSucceeded("Đã thêm lớp học phần.");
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
        return IsAjaxRequest ? PartialView("_FormModal", courseClass) : View(courseClass);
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
            return InvalidForm(model);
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
        return SaveSucceeded("Đã cập nhật lớp học phần.");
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
            const string error =
                "Không thể xóa lớp đang có sinh viên, giảng viên, điểm hoặc lịch thi.";
            TempData["CourseClassError"] = error;
            return ConflictResponse(error);
        }

        context.CourseClasses.Remove(courseClass);
        await context.SaveChangesAsync();
        return DeleteSucceeded("Đã xóa lớp học phần.");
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
