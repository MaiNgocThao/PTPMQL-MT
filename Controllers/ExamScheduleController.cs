using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Controllers;

[Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.ExamsManage)]
public class ExamScheduleController(ApplicationDbContext context) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await context.ExamSchedules
            .AsNoTracking()
            .Include(exam => exam.CourseClass)
                .ThenInclude(courseClass => courseClass.Course)
            .OrderBy(exam => exam.StartsAt)
            .ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadClassesAsync();
        return View(new ExamSchedule());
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
            return View(exam);
        }

        context.ExamSchedules.Add(exam);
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

        var exam = await context.ExamSchedules.FindAsync(id);
        if (exam == null)
        {
            return NotFound();
        }

        await LoadClassesAsync(exam.ClassId);
        return View(exam);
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
            return View(model);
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
        return RedirectToAction(nameof(Index));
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
        return RedirectToAction(nameof(Index));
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
