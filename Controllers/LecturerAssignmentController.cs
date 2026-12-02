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
    UserManager<IdentityUser> userManager) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await context.LecturerAssignments
            .AsNoTracking()
            .Include(assignment => assignment.CourseClass)
                .ThenInclude(courseClass => courseClass.Course)
            .Include(assignment => assignment.Lecturer)
            .OrderBy(assignment => assignment.CourseClass.ClassCode)
            .ThenBy(assignment => assignment.Lecturer.Email)
            .ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadOptionsAsync();
        return View(new LecturerAssignmentViewModel());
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
            return View(model);
        }

        context.LecturerAssignments.Add(new LecturerAssignment
        {
            ClassId = model.ClassId,
            LecturerUserId = model.LecturerUserId
        });
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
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
        return RedirectToAction(nameof(Index));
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
