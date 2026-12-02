using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Controllers;

[Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.CoursesManage)]
public class CourseController(ApplicationDbContext context) : AcademicAjaxController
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
        var query = context.Courses.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var pattern = SearchPattern(searchTerm);
            query = query.Where(course =>
                EF.Functions.Like(course.CourseCode, pattern, "\\") ||
                EF.Functions.Like(course.CourseName, pattern, "\\"));
        }

        var totalCount = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        page = totalPages == 0 ? 1 : Math.Min(page, totalPages);
        var model = new PagedListViewModel<Course>
        {
            Items = await query.OrderBy(course => course.CourseCode)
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
    public IActionResult Create() =>
        IsAjaxRequest
            ? PartialView("_FormModal", new Course())
            : View(new Course());

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var course = await context.Courses.AsNoTracking()
            .FirstOrDefaultAsync(item => item.CourseId == id);
        return course == null ? NotFound() : PartialView("_DetailsModal", course);
    }

    [HttpGet, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmation(int id)
    {
        var course = await context.Courses.AsNoTracking()
            .FirstOrDefaultAsync(item => item.CourseId == id);
        return course == null ? NotFound() : PartialView("_DeleteModal", course);
    }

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
            return InvalidForm(course);
        }

        context.Courses.Add(course);
        await context.SaveChangesAsync();
        return SaveSucceeded("Đã thêm môn học.");
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var course = await context.Courses.FindAsync(id);
        return course == null
            ? NotFound()
            : IsAjaxRequest ? PartialView("_FormModal", course) : View(course);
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
            return InvalidForm(model);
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
        return SaveSucceeded("Đã cập nhật môn học.");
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
            const string error = "Không thể xóa môn học đang có lớp học phần.";
            TempData["CourseError"] = error;
            return ConflictResponse(error);
        }

        context.Courses.Remove(course);
        await context.SaveChangesAsync();
        return DeleteSucceeded("Đã xóa môn học.");
    }
}
