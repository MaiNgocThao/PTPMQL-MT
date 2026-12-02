using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Controllers;

[Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.ReportsRead)]
public class ReportController(ApplicationDbContext context) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var classSummaries = await context.CourseClasses
            .AsNoTracking()
            .OrderBy(courseClass => courseClass.AcademicYear)
            .ThenBy(courseClass => courseClass.Semester)
            .ThenBy(courseClass => courseClass.ClassCode)
            .Select(courseClass => new ClassReportItemViewModel
            {
                ClassCode = courseClass.ClassCode,
                CourseName = courseClass.Course.CourseName,
                AcademicYear = courseClass.AcademicYear,
                Semester = courseClass.Semester,
                EnrollmentCount = context.ClassEnrollments
                    .Count(item => item.ClassId == courseClass.ClassId),
                ScoreCount = context.StudentScores
                    .Count(score => score.ClassId == courseClass.ClassId),
                AverageScore = context.StudentScores
                    .Where(score => score.ClassId == courseClass.ClassId)
                    .Select(score => (double?)score.Score)
                    .Average()
            })
            .ToListAsync();

        return View(new AcademicReportViewModel
        {
            CourseCount = await context.Courses.CountAsync(),
            ClassCount = await context.CourseClasses.CountAsync(),
            EnrollmentCount = await context.ClassEnrollments.CountAsync(),
            ScoreCount = await context.StudentScores.CountAsync(),
            Classes = classSummaries
        });
    }
}
