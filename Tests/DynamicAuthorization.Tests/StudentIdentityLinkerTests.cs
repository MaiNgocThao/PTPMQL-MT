using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DynamicAuthorization.Tests;

public class StudentIdentityLinkerTests
{
    [Fact]
    public async Task ConfirmedEmailLinksOnlyTheMatchingStudentAndIsIdempotent()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        context.Users.Add(new IdentityUser
        {
            Id = "student-user",
            UserName = "student@example.test",
            NormalizedUserName = "STUDENT@EXAMPLE.TEST",
            Email = "student@example.test",
            NormalizedEmail = "STUDENT@EXAMPLE.TEST",
            EmailConfirmed = true
        });
        context.Students.Add(new Student
        {
            StudentCode = "2821050001",
            FullName = "Test Student",
            Email = "STUDENT@EXAMPLE.TEST"
        });
        await context.SaveChangesAsync();

        var linker = new StudentIdentityLinker(context);
        var result = await linker.LinkConfirmedStudentAsync(
            "student-user",
            "student@example.test",
            emailConfirmed: true);

        Assert.Equal(StudentIdentityLinkOutcome.Linked, result);
        Assert.Equal("student-user",
            (await context.Students.SingleAsync()).IdentityUserId);
        Assert.Equal(
            StudentIdentityLinkOutcome.AlreadyLinked,
            await linker.LinkConfirmedStudentAsync(
                "student-user",
                "student@example.test",
                emailConfirmed: true));
    }

    [Fact]
    public async Task UnconfirmedOrAmbiguousEmailDoesNotLinkAnyStudent()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        context.Users.Add(new IdentityUser
        {
            Id = "student-user",
            UserName = "student@example.test",
            NormalizedUserName = "STUDENT@EXAMPLE.TEST",
            Email = "student@example.test",
            NormalizedEmail = "STUDENT@EXAMPLE.TEST"
        });
        context.Students.AddRange(
            new Student
            {
                StudentCode = "2821050001",
                FullName = "Student One",
                Email = "student@example.test"
            },
            new Student
            {
                StudentCode = "2821050002",
                FullName = "Student Two",
                Email = "STUDENT@example.test"
            });
        await context.SaveChangesAsync();

        var linker = new StudentIdentityLinker(context);
        Assert.Equal(
            StudentIdentityLinkOutcome.EmailNotConfirmed,
            await linker.LinkConfirmedStudentAsync(
                "student-user",
                "student@example.test",
                emailConfirmed: false));
        Assert.Equal(
            StudentIdentityLinkOutcome.AmbiguousStudent,
            await linker.LinkConfirmedStudentAsync(
                "student-user",
                "student@example.test",
                emailConfirmed: true));
        Assert.All(await context.Students.ToListAsync(),
            student => Assert.Null(student.IdentityUserId));
    }

    private static ApplicationDbContext CreateContext(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;
        return new ApplicationDbContext(options);
    }
}
