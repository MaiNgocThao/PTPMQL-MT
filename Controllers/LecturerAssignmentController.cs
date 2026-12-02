using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Controllers;

[Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.LecturerAssignmentsManage)]
public class LecturerAssignmentController(
    ApplicationDbContext context,
    UserManager<IdentityUser> userManager) : AcademicAjaxController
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
        var query = context.LecturerAssignments
            .AsNoTracking()
            .Include(assignment => assignment.CourseClass)
                .ThenInclude(courseClass => courseClass.Course)
            .Include(assignment => assignment.Lecturer)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var pattern = SearchPattern(searchTerm);
            query = query.Where(assignment =>
                EF.Functions.Like(assignment.CourseClass.ClassCode, pattern, "\\") ||
                EF.Functions.Like(assignment.CourseClass.Course.CourseName, pattern, "\\") ||
                EF.Functions.Like(assignment.Lecturer.Email!, pattern, "\\") ||
                EF.Functions.Like(assignment.Lecturer.UserName!, pattern, "\\"));
        }

        var totalCount = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        page = totalPages == 0 ? 1 : Math.Min(page, totalPages);
        var model = new PagedListViewModel<LecturerAssignment>
        {
            Items = await query.OrderBy(assignment => assignment.CourseClass.ClassCode)
                .ThenBy(assignment => assignment.Lecturer.Email)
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
        await LoadOptionsAsync();
        var model = new LecturerAssignmentViewModel();
        return IsAjaxRequest ? PartialView("_FormModal", model) : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int classId, string lecturerUserId)
    {
        var assignment = await context.LecturerAssignments
            .AsNoTracking()
            .Include(item => item.CourseClass)
                .ThenInclude(item => item.Course)
            .Include(item => item.Lecturer)
            .FirstOrDefaultAsync(item =>
                item.ClassId == classId &&
                item.LecturerUserId == lecturerUserId);
        return assignment == null
            ? NotFound()
            : PartialView("_DetailsModal", assignment);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int classId, string lecturerUserId)
    {
        var assignment = await context.LecturerAssignments
            .AsNoTracking()
            .FirstOrDefaultAsync(item =>
                item.ClassId == classId &&
                item.LecturerUserId == lecturerUserId);
        if (assignment == null)
        {
            return NotFound();
        }

        var model = new LecturerAssignmentViewModel
        {
            OriginalClassId = assignment.ClassId,
            OriginalLecturerUserId = assignment.LecturerUserId,
            ClassId = assignment.ClassId,
            LecturerUserId = assignment.LecturerUserId
        };
        await LoadOptionsAsync(model.ClassId, model.LecturerUserId);
        return PartialView("_FormModal", model);
    }

    [HttpGet, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmation(int classId, string lecturerUserId)
    {
        var assignment = await context.LecturerAssignments
            .AsNoTracking()
            .Include(item => item.CourseClass)
                .ThenInclude(item => item.Course)
            .Include(item => item.Lecturer)
            .FirstOrDefaultAsync(item =>
                item.ClassId == classId &&
                item.LecturerUserId == lecturerUserId);
        return assignment == null
            ? NotFound()
            : PartialView("_DeleteModal", assignment);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(LecturerAssignmentViewModel model)
    {
        var courseClassExists = await context.CourseClasses
            .AnyAsync(item => item.ClassId == model.ClassId);
        var lecturer = await userManager.FindByIdAsync(model.LecturerUserId);
        if (!courseClassExists)
        {
            ModelState.AddModelError(nameof(model.ClassId), "Lớp học phần không tồn tại.");
        }

        if (lecturer == null || !await userManager.IsInRoleAsync(lecturer, "Lecturer"))
        {
            ModelState.AddModelError(
                nameof(model.LecturerUserId),
                "Chỉ có thể phân công tài khoản đang thuộc role Lecturer.");
        }

        if (courseClassExists && lecturer != null &&
            await userManager.IsInRoleAsync(lecturer, "Lecturer") &&
            await context.LecturerAssignments.AnyAsync(
                item => item.ClassId == model.ClassId &&
                        item.LecturerUserId == model.LecturerUserId))
        {
            ModelState.AddModelError(string.Empty, "Giảng viên đã được phân công vào lớp này.");
        }

        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync(model.ClassId, model.LecturerUserId);
            return InvalidForm(model);
        }

        context.LecturerAssignments.Add(new LecturerAssignment
        {
            ClassId = model.ClassId,
            LecturerUserId = model.LecturerUserId
        });
        await context.SaveChangesAsync();
        return SaveSucceeded("Đã phân công giảng viên.");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(LecturerAssignmentViewModel model)
    {
        var assignment = await context.LecturerAssignments.FindAsync(
            model.OriginalClassId,
            model.OriginalLecturerUserId);
        if (assignment == null)
        {
            return NotFound();
        }

        var classExists = await context.CourseClasses
            .AnyAsync(item => item.ClassId == model.ClassId);
        var lecturer = await userManager.FindByIdAsync(model.LecturerUserId);
        var validLecturer = lecturer != null &&
            await userManager.IsInRoleAsync(lecturer, "Lecturer");
        if (!classExists)
        {
            ModelState.AddModelError(nameof(model.ClassId), "Lớp học phần không tồn tại.");
        }
        if (!validLecturer)
        {
            ModelState.AddModelError(
                nameof(model.LecturerUserId),
                "Chỉ có thể phân công tài khoản đang thuộc role Lecturer.");
        }

        var changed = model.ClassId != assignment.ClassId ||
            !string.Equals(
                model.LecturerUserId,
                assignment.LecturerUserId,
                StringComparison.Ordinal);
        if (changed && classExists && validLecturer &&
            await context.LecturerAssignments.AnyAsync(item =>
                item.ClassId == model.ClassId &&
                item.LecturerUserId == model.LecturerUserId))
        {
            ModelState.AddModelError(string.Empty, "Giảng viên đã được phân công vào lớp này.");
        }

        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync(model.ClassId, model.LecturerUserId);
            return InvalidForm(model);
        }

        if (changed)
        {
            context.LecturerAssignments.Remove(assignment);
            context.LecturerAssignments.Add(new LecturerAssignment
            {
                ClassId = model.ClassId,
                LecturerUserId = model.LecturerUserId
            });
        }
        await context.SaveChangesAsync();
        return SaveSucceeded("Đã cập nhật phân công giảng viên.");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int classId, string lecturerUserId)
    {
        var assignment = await context.LecturerAssignments.FindAsync(classId, lecturerUserId);
        if (assignment == null)
        {
            return NotFound();
        }

        context.LecturerAssignments.Remove(assignment);
        await context.SaveChangesAsync();
        return DeleteSucceeded("Đã gỡ phân công giảng viên.");
    }

    private async Task LoadOptionsAsync(
        int? selectedClassId = null,
        string? selectedLecturerUserId = null)
    {
        ViewBag.Classes = new SelectList(
            await context.CourseClasses
                .AsNoTracking()
                .OrderBy(item => item.ClassCode)
                .ToListAsync(),
            nameof(CourseClass.ClassId),
            nameof(CourseClass.ClassCode),
            selectedClassId);

        var lecturers = await userManager.GetUsersInRoleAsync("Lecturer");
        ViewBag.Lecturers = new SelectList(
            lecturers.OrderBy(user => user.Email),
            nameof(IdentityUser.Id),
            nameof(IdentityUser.Email),
            selectedLecturerUserId);
    }
}
