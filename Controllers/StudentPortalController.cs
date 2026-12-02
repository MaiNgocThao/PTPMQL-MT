using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using DemoMVC1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Controllers;

[Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.StudentsReadSelf)]
public class StudentPortalController(
    ApplicationDbContext context,
    UserManager<IdentityUser> userManager,
    StudentIdentityLinker studentIdentityLinker) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var (user, student, outcome) = await GetCurrentStudentAsync();
        if (user == null)
        {
            return Challenge();
        }

        return View(new StudentPortalViewModel
        {
            Student = student,
            LinkMessage = GetLinkMessage(outcome)
        });
    }

    [HttpGet]
    [Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.GradesReadSelf)]
    public async Task<IActionResult> Grades()
    {
        var (user, student, outcome) = await GetCurrentStudentAsync();
        if (user == null)
        {
            return Challenge();
        }

        var scores = student == null
            ? []
            : await context.StudentScores
                .AsNoTracking()
                .Where(score => score.StudentCode == student.StudentCode)
                .OrderBy(score => score.Subject)
                .ToListAsync();

        return View(new StudentPortalViewModel
        {
            Student = student,
            Scores = scores,
            LinkMessage = GetLinkMessage(outcome)
        });
    }

    [HttpGet]
    [Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.ExamsReadSelf)]
    public async Task<IActionResult> Exams()
    {
        var (user, student, outcome) = await GetCurrentStudentAsync();
        if (user == null)
        {
            return Challenge();
        }

        var exams = student == null
            ? []
            : await context.ExamSchedules
                .AsNoTracking()
                .Where(exam => context.ClassEnrollments.Any(enrollment =>
                    enrollment.ClassId == exam.ClassId &&
                    enrollment.StudentCode == student.StudentCode))
                .Include(exam => exam.CourseClass)
                    .ThenInclude(courseClass => courseClass.Course)
                .OrderBy(exam => exam.StartsAt)
                .ToListAsync();

        return View(new StudentPortalViewModel
        {
            Student = student,
            Exams = exams,
            LinkMessage = GetLinkMessage(outcome)
        });
    }

    private async Task<(IdentityUser? User, Student? Student, StudentIdentityLinkOutcome Outcome)>
        GetCurrentStudentAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user == null)
        {
            return (null, null, StudentIdentityLinkOutcome.EmailNotConfirmed);
        }

        var outcome = await studentIdentityLinker.LinkConfirmedStudentAsync(
            user.Id,
            user.Email,
            user.EmailConfirmed);

        var student = await context.Students
            .AsNoTracking()
            .Include(item => item.Faculty)
            .SingleOrDefaultAsync(item => item.IdentityUserId == user.Id);

        return (user, student, outcome);
    }

    private static string GetLinkMessage(StudentIdentityLinkOutcome outcome) =>
        outcome switch
        {
            StudentIdentityLinkOutcome.EmailNotConfirmed =>
                "Vui lòng xác thực email trước khi truy cập hồ sơ sinh viên.",
            StudentIdentityLinkOutcome.NoMatchingStudent =>
                "Chưa tìm thấy hồ sơ sinh viên khớp với email tài khoản.",
            StudentIdentityLinkOutcome.AmbiguousStudent =>
                "Email tài khoản khớp nhiều hồ sơ; vui lòng liên hệ phòng đào tạo.",
            StudentIdentityLinkOutcome.StudentLinkedToAnotherAccount =>
                "Hồ sơ đã được liên kết với tài khoản khác; vui lòng liên hệ phòng đào tạo.",
            StudentIdentityLinkOutcome.Linked =>
                "Đã liên kết tài khoản với hồ sơ sinh viên.",
            _ => "Tài khoản đã được liên kết với hồ sơ sinh viên."
        };
}
