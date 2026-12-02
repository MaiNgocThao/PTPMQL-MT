using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Controllers;

[Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.ExamsManage)]
public class ExamScheduleController(ApplicationDbContext context) : AcademicAjaxController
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
        var query = context.ExamSchedules
            .AsNoTracking()
            .Include(exam => exam.CourseClass)
                .ThenInclude(courseClass => courseClass.Course)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var pattern = SearchPattern(searchTerm);
            query = query.Where(exam =>
                EF.Functions.Like(exam.ExamName, pattern, "\\") ||
                EF.Functions.Like(exam.Room, pattern, "\\") ||
                EF.Functions.Like(exam.CourseClass.ClassCode, pattern, "\\") ||
                EF.Functions.Like(exam.CourseClass.Course.CourseName, pattern, "\\"));
        }

        var totalCount = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        page = totalPages == 0 ? 1 : Math.Min(page, totalPages);
        var model = new PagedListViewModel<ExamSchedule>
        {
            Items = await query.OrderBy(exam => exam.StartsAt)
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
        await LoadClassesAsync();
        var model = new ExamSchedule();
        return IsAjaxRequest ? PartialView("_FormModal", model) : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var exam = await context.ExamSchedules
            .AsNoTracking()
            .Include(item => item.CourseClass)
                .ThenInclude(item => item.Course)
            .FirstOrDefaultAsync(item => item.ExamScheduleId == id);
        return exam == null ? NotFound() : PartialView("_DetailsModal", exam);
    }

    [HttpGet, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmation(int id)
    {
        var exam = await context.ExamSchedules
            .AsNoTracking()
            .Include(item => item.CourseClass)
                .ThenInclude(item => item.Course)
            .FirstOrDefaultAsync(item => item.ExamScheduleId == id);
        return exam == null ? NotFound() : PartialView("_DeleteModal", exam);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("ClassId,ExamName,StartsAt,Room")] ExamSchedule exam)
    {
        exam.ExamName = exam.ExamName.Trim();
        exam.Room = exam.Room.Trim();
        if (!await context.CourseClasses.AnyAsync(item => item.ClassId == exam.ClassId))
        {
            ModelState.AddModelError(nameof(exam.ClassId), "Lớp học phần không tồn tại.");
        }

        if (!ModelState.IsValid)
        {
            await LoadClassesAsync(exam.ClassId);
            return InvalidForm(exam);
        }

        context.ExamSchedules.Add(exam);
        await context.SaveChangesAsync();
        return SaveSucceeded("Đã thêm lịch thi.");
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var exam = await context.ExamSchedules.FindAsync(id);
        if (exam == null)
        {
            return NotFound();
        }

        await LoadClassesAsync(exam.ClassId);
        return IsAjaxRequest ? PartialView("_FormModal", exam) : View(exam);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("ExamScheduleId,ClassId,ExamName,StartsAt,Room")] ExamSchedule model)
    {
        if (id != model.ExamScheduleId)
        {
            return NotFound();
        }

        model.ExamName = model.ExamName.Trim();
        model.Room = model.Room.Trim();
        if (!await context.CourseClasses.AnyAsync(item => item.ClassId == model.ClassId))
        {
            ModelState.AddModelError(nameof(model.ClassId), "Lớp học phần không tồn tại.");
        }

        if (!ModelState.IsValid)
        {
            await LoadClassesAsync(model.ClassId);
            return InvalidForm(model);
        }

        var exam = await context.ExamSchedules.FindAsync(id);
        if (exam == null)
        {
            return NotFound();
        }

        exam.ClassId = model.ClassId;
        exam.ExamName = model.ExamName;
        exam.StartsAt = model.StartsAt;
        exam.Room = model.Room;
        await context.SaveChangesAsync();
        return SaveSucceeded("Đã cập nhật lịch thi.");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var exam = await context.ExamSchedules.FindAsync(id);
        if (exam == null)
        {
            return NotFound();
        }

        context.ExamSchedules.Remove(exam);
        await context.SaveChangesAsync();
        return DeleteSucceeded("Đã xóa lịch thi.");
    }

    private async Task LoadClassesAsync(int? selectedClassId = null)
    {
        ViewBag.Classes = new SelectList(
            await context.CourseClasses
                .AsNoTracking()
                .Include(courseClass => courseClass.Course)
                .OrderBy(courseClass => courseClass.ClassCode)
                .ToListAsync(),
            nameof(CourseClass.ClassId),
            nameof(CourseClass.ClassCode),
            selectedClassId);
    }
}
