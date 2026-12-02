using System.Security.Claims;
using DemoMVC1.Controllers;
using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DynamicAuthorization.Tests;

public class StudentPortalScopeTests
{
    [Fact]
    public async Task StudentPortalReturnsOnlyScoresAndExamsForLinkedIdentity()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<IdentityUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await context.Database.EnsureCreatedAsync();

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        Assert.True((await roleManager.CreateAsync(new IdentityRole("Student"))).Succeeded);
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var studentUser = NewUser("student@example.test");
        var otherUser = NewUser("other@example.test");
        Assert.True((await userManager.CreateAsync(studentUser, "Student@123!")).Succeeded);
        Assert.True((await userManager.CreateAsync(otherUser, "Student@123!")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(studentUser, "Student")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(otherUser, "Student")).Succeeded);

        var firstStudent = new Student
        {
            StudentCode = "2821050001",
            FullName = "Linked Student",
            Email = studentUser.Email!
        };
        var secondStudent = new Student
        {
            StudentCode = "2821050002",
            FullName = "Other Student",
            Email = otherUser.Email!
        };
        var course = new Course
        {
            CourseCode = "SCOPE01",
            CourseName = "Scope Course",
            Credits = 3
        };
        var firstClass = new CourseClass
        {
            ClassCode = "SCOPE-A",
            AcademicYear = "2026-2027",
            Semester = 1,
            Course = course
        };
        var secondClass = new CourseClass
        {
            ClassCode = "SCOPE-B",
            AcademicYear = "2026-2027",
            Semester = 1,
            Course = course
        };
        context.Students.AddRange(firstStudent, secondStudent);
        context.CourseClasses.AddRange(firstClass, secondClass);
        await context.SaveChangesAsync();
        context.ClassEnrollments.AddRange(
            new ClassEnrollment { ClassId = firstClass.ClassId, StudentCode = firstStudent.StudentCode },
            new ClassEnrollment { ClassId = secondClass.ClassId, StudentCode = secondStudent.StudentCode });
        context.StudentScores.AddRange(
            new StudentScore
            {
                ClassId = firstClass.ClassId,
                StudentCode = firstStudent.StudentCode,
                Subject = "Own Course",
                Score = 9
            },
            new StudentScore
            {
                ClassId = secondClass.ClassId,
                StudentCode = secondStudent.StudentCode,
                Subject = "Other Course",
                Score = 2
            });
        context.ExamSchedules.AddRange(
            new ExamSchedule
            {
                ClassId = firstClass.ClassId,
                ExamName = "Own Exam",
                StartsAt = DateTime.UtcNow.AddDays(1),
                Room = "Room A"
            },
            new ExamSchedule
            {
                ClassId = secondClass.ClassId,
                ExamName = "Other Exam",
                StartsAt = DateTime.UtcNow.AddDays(2),
                Room = "Room B"
            });
        await context.SaveChangesAsync();

        var controller = new StudentPortalController(
            context,
            userManager,
            new StudentIdentityLinker(context))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, studentUser.Id)],
                        "test"))
                }
            }
        };

        var gradesResult = Assert.IsType<ViewResult>(await controller.Grades());
        var grades = Assert.IsType<StudentPortalViewModel>(gradesResult.Model);
        Assert.Equal([firstStudent.StudentCode], grades.Scores.Select(score => score.StudentCode));
        Assert.Contains(grades.Scores, score => score.Subject == "Own Course");

        var examsResult = Assert.IsType<ViewResult>(await controller.Exams());
        var exams = Assert.IsType<StudentPortalViewModel>(examsResult.Model);
        Assert.Equal(["Own Exam"], exams.Exams.Select(exam => exam.ExamName));
    }

    private static IdentityUser NewUser(string email) => new()
    {
        UserName = email,
        Email = email,
        EmailConfirmed = true
    };
}
