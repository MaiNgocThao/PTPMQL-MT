using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Controllers;

[Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.ClassesManage)]
public class ClassEnrollmentController(ApplicationDbContext context) : AcademicAjaxController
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
        var query = context.ClassEnrollments
            .AsNoTracking()
            .Include(enrollment => enrollment.CourseClass)
                .ThenInclude(courseClass => courseClass.Course)
            .Include(enrollment => enrollment.Student)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var pattern = SearchPattern(searchTerm);
            query = query.Where(enrollment =>
                EF.Functions.Like(enrollment.CourseClass.ClassCode, pattern, "\\") ||
                EF.Functions.Like(enrollment.CourseClass.Course.CourseName, pattern, "\\") ||
                EF.Functions.Like(enrollment.StudentCode, pattern, "\\") ||
                EF.Functions.Like(enrollment.Student.FullName, pattern, "\\"));
        }

        var totalCount = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        page = totalPages == 0 ? 1 : Math.Min(page, totalPages);
        var model = new PagedListViewModel<ClassEnrollment>
        {
            Items = await query.OrderBy(enrollment => enrollment.CourseClass.ClassCode)
                .ThenBy(enrollment => enrollment.StudentCode)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(),
            SearchTerm = searchTerm,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
        ViewBag.EnrollmentError = TempData["EnrollmentError"];
        return IsAjaxRequest ? PartialView("_List", model) : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadOptionsAsync();
        var model = new ClassEnrollmentViewModel();
        return IsAjaxRequest ? PartialView("_FormModal", model) : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int classId, string studentCode)
    {
        var enrollment = await context.ClassEnrollments
            .AsNoTracking()
            .Include(item => item.CourseClass)
                .ThenInclude(item => item.Course)
            .Include(item => item.Student)
            .FirstOrDefaultAsync(item =>
                item.ClassId == classId && item.StudentCode == studentCode);
        return enrollment == null
            ? NotFound()
            : PartialView("_DetailsModal", enrollment);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int classId, string studentCode)
    {
        var enrollment = await context.ClassEnrollments
            .AsNoTracking()
            .FirstOrDefaultAsync(item =>
                item.ClassId == classId && item.StudentCode == studentCode);
        if (enrollment == null)
        {
            return NotFound();
        }

        var model = new ClassEnrollmentViewModel
        {
            OriginalClassId = enrollment.ClassId,
            OriginalStudentCode = enrollment.StudentCode,
            ClassId = enrollment.ClassId,
            StudentCode = enrollment.StudentCode
        };
        await LoadOptionsAsync(model.ClassId, model.StudentCode);
        return PartialView("_FormModal", model);
    }

    [HttpGet, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmation(int classId, string studentCode)
    {
        var enrollment = await context.ClassEnrollments
            .AsNoTracking()
            .Include(item => item.CourseClass)
                .ThenInclude(item => item.Course)
            .Include(item => item.Student)
            .FirstOrDefaultAsync(item =>
                item.ClassId == classId && item.StudentCode == studentCode);
        return enrollment == null
            ? NotFound()
            : PartialView("_DeleteModal", enrollment);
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
            return InvalidForm(model);
        }

        context.ClassEnrollments.Add(new ClassEnrollment
        {
            ClassId = model.ClassId,
            StudentCode = model.StudentCode
        });
        await context.SaveChangesAsync();
        return SaveSucceeded("Đã ghi danh sinh viên.");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ClassEnrollmentViewModel model)
    {
        var enrollment = await context.ClassEnrollments.FindAsync(
            model.OriginalClassId,
            model.OriginalStudentCode);
        if (enrollment == null)
        {
            return NotFound();
        }

        var classExists = await context.CourseClasses
            .AnyAsync(item => item.ClassId == model.ClassId);
        var studentExists = await context.Students
            .AnyAsync(item => item.StudentCode == model.StudentCode);
        if (!classExists)
        {
            ModelState.AddModelError(nameof(model.ClassId), "Lớp học phần không tồn tại.");
        }
        if (!studentExists)
        {
            ModelState.AddModelError(nameof(model.StudentCode), "Sinh viên không tồn tại.");
        }

        var changed = model.ClassId != enrollment.ClassId ||
            !string.Equals(model.StudentCode, enrollment.StudentCode, StringComparison.Ordinal);
        if (changed && classExists && studentExists &&
            await context.ClassEnrollments.AnyAsync(item =>
                item.ClassId == model.ClassId &&
                item.StudentCode == model.StudentCode))
        {
            ModelState.AddModelError(string.Empty, "Sinh viên đã được ghi danh vào lớp này.");
        }
        if (changed && await context.StudentScores.AnyAsync(score =>
                score.ClassId == enrollment.ClassId &&
                score.StudentCode == enrollment.StudentCode))
        {
            ModelState.AddModelError(
                string.Empty,
                "Không thể đổi lớp hoặc sinh viên khi bản ghi ghi danh đã có điểm.");
        }

        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync(model.ClassId, model.StudentCode);
            return InvalidForm(model);
        }

        if (changed)
        {
            context.ClassEnrollments.Remove(enrollment);
            context.ClassEnrollments.Add(new ClassEnrollment
            {
                ClassId = model.ClassId,
                StudentCode = model.StudentCode,
                EnrolledAt = enrollment.EnrolledAt
            });
        }
        await context.SaveChangesAsync();
        return SaveSucceeded("Đã cập nhật ghi danh.");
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
            const string error =
                "Không thể bỏ ghi danh khi sinh viên đã có điểm trong lớp.";
            TempData["EnrollmentError"] = error;
            return ConflictResponse(error);
        }

        context.ClassEnrollments.Remove(enrollment);
        await context.SaveChangesAsync();
        return DeleteSucceeded("Đã bỏ ghi danh sinh viên.");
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
