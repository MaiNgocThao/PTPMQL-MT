using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using DemoMVC1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Controllers;

[Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.GradesRead)]
public class StudentScoreController(
    ApplicationDbContext context,
    UserManager<IdentityUser> userManager,
    GradeAccessService gradeAccessService) : AcademicAjaxController
{
    [HttpGet]
    public async Task<IActionResult> Index(
        string? searchTerm,
        int page = 1,
        int pageSize = 10)
    {
        var userId = userManager.GetUserId(User);
        if (userId == null)
        {
            return Challenge();
        }

        var isGlobal = await gradeAccessService.HasGlobalGradeAccessAsync(userId);
        var accessibleClassIds =
            await gradeAccessService.GetAccessibleClassIdsAsync(userId);
        var scores = context.StudentScores
            .AsNoTracking()
            .Include(score => score.Student)
            .Include(score => score.CourseClass)
                .ThenInclude(courseClass => courseClass!.Course)
            .AsQueryable();

        if (!isGlobal)
        {
            scores = scores.Where(score =>
                score.ClassId.HasValue &&
                accessibleClassIds.Contains(score.ClassId.Value));
        }

        page = Math.Max(page, 1);
        pageSize = pageSize is 5 or 10 or 20 or 50 ? pageSize : 10;
        searchTerm = searchTerm?.Trim();
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var pattern = SearchPattern(searchTerm);
            scores = scores.Where(score =>
                EF.Functions.Like(score.StudentCode, pattern, "\\") ||
                EF.Functions.Like(score.Student.FullName, pattern, "\\") ||
                EF.Functions.Like(score.Subject, pattern, "\\") ||
                (score.CourseClass != null &&
                 EF.Functions.Like(score.CourseClass.ClassCode, pattern, "\\")));
        }

        var totalCount = await scores.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        page = totalPages == 0 ? 1 : Math.Min(page, totalPages);
        var model = new PagedListViewModel<StudentScore>
        {
            Items = await scores.OrderBy(score => score.StudentCode)
                .ThenBy(score => score.Subject)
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
    [Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.GradesCreate)]
    public async Task<IActionResult> Create()
    {
        var userId = userManager.GetUserId(User);
        if (userId == null)
        {
            return Challenge();
        }

        await LoadOptionsAsync(userId);
        var model = new StudentScoreViewModel();
        return IsAjaxRequest ? PartialView("_FormModal", model) : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var score = await context.StudentScores
            .AsNoTracking()
            .Include(item => item.Student)
            .Include(item => item.CourseClass)
                .ThenInclude(item => item!.Course)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (score == null)
        {
            return NotFound();
        }

        if (score.ClassId is int classId && !await CanManageClassAsync(classId))
        {
            return Forbid();
        }
        if (score.ClassId == null && !await HasGlobalAccessAsync())
        {
            return Forbid();
        }

        return PartialView("_DetailsModal", score);
    }

    [HttpGet, ActionName("Delete")]
    [Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.GradesDelete)]
    public async Task<IActionResult> DeleteConfirmation(int id)
    {
        var score = await context.StudentScores
            .AsNoTracking()
            .Include(item => item.Student)
            .Include(item => item.CourseClass)
                .ThenInclude(item => item!.Course)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (score == null)
        {
            return NotFound();
        }

        if (score.ClassId is int classId && !await CanManageClassAsync(classId))
        {
            return Forbid();
        }
        if (score.ClassId == null && !await HasGlobalAccessAsync())
        {
            return Forbid();
        }

        return PartialView("_DeleteModal", score);
    }

    [HttpPost]
    [Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.GradesCreate)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StudentScoreViewModel model)
    {
        var userId = userManager.GetUserId(User);
        if (userId == null)
        {
            return Challenge();
        }

        if (model.ClassId == null)
        {
            ModelState.AddModelError(
                nameof(model.ClassId),
                "Vui lòng chọn lớp học phần.");
            await LoadOptionsAsync(userId);
            return InvalidForm(model);
        }

        if (!await gradeAccessService.CanManageClassAsync(userId, model.ClassId.Value))
        {
            return Forbid();
        }

        var enrollment = await context.ClassEnrollments
            .AsNoTracking()
            .Include(item => item.CourseClass)
                .ThenInclude(courseClass => courseClass.Course)
            .FirstOrDefaultAsync(item =>
                item.ClassId == model.ClassId.Value &&
                item.StudentCode == model.StudentCode);
        if (enrollment == null)
        {
            ModelState.AddModelError(
                nameof(model.StudentCode),
                "Sinh viên chưa được ghi danh vào lớp này.");
        }

        if (await context.StudentScores.AnyAsync(score =>
                score.ClassId == model.ClassId &&
                score.StudentCode == model.StudentCode))
        {
            ModelState.AddModelError(
                string.Empty,
                "Sinh viên đã có điểm trong lớp học phần này.");
        }

        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync(userId, model.ClassId, model.StudentCode);
            return InvalidForm(model);
        }

        context.StudentScores.Add(new StudentScore
        {
            ClassId = model.ClassId!.Value,
            StudentCode = model.StudentCode,
            Subject = enrollment!.CourseClass.Course.CourseName,
            Score = model.Score
        });
        await context.SaveChangesAsync();
        return SaveSucceeded("Đã nhập điểm.");
    }

    [HttpGet]
    [Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.GradesUpdate)]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var score = await context.StudentScores
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id);
        if (score == null)
        {
            return NotFound();
        }

        if (score.ClassId is int classId &&
            !await CanManageClassAsync(classId))
        {
            return Forbid();
        }

        if (score.ClassId == null && !await HasGlobalAccessAsync())
        {
            return Forbid();
        }

        var model = new StudentScoreViewModel
        {
            Id = score.Id,
            ClassId = score.ClassId,
            StudentCode = score.StudentCode,
            Score = score.Score
        };
        return IsAjaxRequest ? PartialView("_FormModal", model) : View(model);
    }

    [HttpPost]
    [Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.GradesUpdate)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, StudentScoreViewModel model)
    {
        if (id != model.Id)
        {
            return NotFound();
        }

        var score = await context.StudentScores.FindAsync(id);
        if (score == null)
        {
            return NotFound();
        }

        if (score.ClassId is int classId &&
            !await CanManageClassAsync(classId))
        {
            return Forbid();
        }

        if (score.ClassId == null && !await HasGlobalAccessAsync())
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync(
                userManager.GetUserId(User)!,
                model.ClassId,
                model.StudentCode);
            return InvalidForm(model);
        }

        score.Score = model.Score;
        await context.SaveChangesAsync();
        return SaveSucceeded("Đã cập nhật điểm.");
    }

    [HttpPost]
    [Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.GradesDelete)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var score = await context.StudentScores.FindAsync(id);
        if (score == null)
        {
            return NotFound();
        }

        if (score.ClassId is int classId &&
            !await CanManageClassAsync(classId))
        {
            return Forbid();
        }

        if (score.ClassId == null && !await HasGlobalAccessAsync())
        {
            return Forbid();
        }

        context.StudentScores.Remove(score);
        await context.SaveChangesAsync();
        return DeleteSucceeded("Đã xóa điểm.");
    }

    private async Task<bool> CanManageClassAsync(int classId)
    {
        var userId = userManager.GetUserId(User);
        return userId != null &&
            await gradeAccessService.CanManageClassAsync(userId, classId);
    }

    private async Task<bool> HasGlobalAccessAsync()
    {
        var userId = userManager.GetUserId(User);
        return userId != null &&
            await gradeAccessService.HasGlobalGradeAccessAsync(userId);
    }

    private async Task LoadOptionsAsync(
        string userId,
        int? selectedClassId = null,
        string? selectedStudentCode = null)
    {
        var classIds = await gradeAccessService.GetAccessibleClassIdsAsync(userId);
        var classes = await context.CourseClasses
            .AsNoTracking()
            .Where(item => classIds.Contains(item.ClassId))
            .OrderBy(item => item.ClassCode)
            .ToListAsync();
        ViewBag.Classes = new SelectList(
            classes,
            nameof(CourseClass.ClassId),
            nameof(CourseClass.ClassCode),
            selectedClassId);

        var studentCodes = await context.ClassEnrollments
            .AsNoTracking()
            .Where(item => classIds.Contains(item.ClassId))
            .Select(item => item.StudentCode)
            .Distinct()
            .ToListAsync();
        ViewBag.Students = new SelectList(
            await context.Students
                .AsNoTracking()
                .Where(student => studentCodes.Contains(student.StudentCode))
                .OrderBy(student => student.StudentCode)
                .Select(student => new
                {
                    student.StudentCode,
                    Display = student.StudentCode + " - " + student.FullName
                })
                .ToListAsync(),
            nameof(Student.StudentCode),
            "Display",
            selectedStudentCode);
    }

}
