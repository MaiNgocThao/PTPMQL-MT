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
    GradeAccessService gradeAccessService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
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

        return View(await scores
            .OrderBy(score => score.StudentCode)
            .ThenBy(score => score.Subject)
            .ToListAsync());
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
        return View(new StudentScoreViewModel());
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
            return View(model);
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
            return View(model);
        }

        context.StudentScores.Add(new StudentScore
        {
            ClassId = model.ClassId!.Value,
            StudentCode = model.StudentCode,
            Subject = enrollment!.CourseClass.Course.CourseName,
            Score = model.Score
        });
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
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

        return View(new StudentScoreViewModel
        {
            Id = score.Id,
            ClassId = score.ClassId,
            StudentCode = score.StudentCode,
            Score = score.Score
        });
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
            return View(model);
        }

        score.Score = model.Score;
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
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
        return RedirectToAction(nameof(Index));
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
