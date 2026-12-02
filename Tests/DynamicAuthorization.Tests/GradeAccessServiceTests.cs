using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DynamicAuthorization.Tests;

public class GradeAccessServiceTests
{
    [Fact]
    public async Task LecturerCanManageOnlyAssignedClassesWhileStaffHasGlobalScope()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new ApplicationDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var lecturerRole = new IdentityRole("Lecturer")
        {
            Id = "lecturer-role",
            NormalizedName = "LECTURER"
        };
        var staffRole = new IdentityRole("AcademicStaff")
        {
            Id = "staff-role",
            NormalizedName = "ACADEMICSTAFF"
        };
        var studentRole = new IdentityRole("Student")
        {
            Id = "student-role",
            NormalizedName = "STUDENT"
        };
        context.Roles.AddRange(lecturerRole, staffRole, studentRole);

        var lecturer = NewUser("lecturer-user");
        var staff = NewUser("staff-user");
        var student = NewUser("student-user");
        context.Users.AddRange(lecturer, staff, student);
        context.UserRoles.AddRange(
            new IdentityUserRole<string>
            {
                UserId = lecturer.Id,
                RoleId = lecturerRole.Id
            },
            new IdentityUserRole<string>
            {
                UserId = staff.Id,
                RoleId = staffRole.Id
            },
            new IdentityUserRole<string>
            {
                UserId = student.Id,
                RoleId = studentRole.Id
            });

        var course = new Course
        {
            CourseCode = "CS101",
            CourseName = "Computer Science",
            Credits = 3
        };
        var assignedClass = new CourseClass
        {
            ClassCode = "CS101-A",
            AcademicYear = "2026-2027",
            Semester = 1,
            Course = course
        };
        var unassignedClass = new CourseClass
        {
            ClassCode = "CS101-B",
            AcademicYear = "2026-2027",
            Semester = 1,
            Course = course
        };
        context.CourseClasses.AddRange(assignedClass, unassignedClass);
        await context.SaveChangesAsync();
        context.LecturerAssignments.Add(new LecturerAssignment
        {
            ClassId = assignedClass.ClassId,
            LecturerUserId = lecturer.Id
        });
        await context.SaveChangesAsync();

        var service = new GradeAccessService(context);

        Assert.True(await service.CanManageClassAsync(
            lecturer.Id,
            assignedClass.ClassId));
        Assert.False(await service.CanManageClassAsync(
            lecturer.Id,
            unassignedClass.ClassId));
        Assert.False(await service.CanManageClassAsync(
            student.Id,
            assignedClass.ClassId));
        Assert.True(await service.CanManageClassAsync(
            staff.Id,
            unassignedClass.ClassId));
        Assert.Equal(
            [assignedClass.ClassId, unassignedClass.ClassId],
            (await service.GetAccessibleClassIdsAsync(staff.Id)).Order().ToArray());
    }

    private static IdentityUser NewUser(string id) => new()
    {
        Id = id,
        UserName = $"{id}@example.test",
        NormalizedUserName = $"{id}@EXAMPLE.TEST".ToUpperInvariant(),
        Email = $"{id}@example.test",
        NormalizedEmail = $"{id}@EXAMPLE.TEST".ToUpperInvariant()
    };
}
