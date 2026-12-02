using DemoMVC1.Controllers;
using DemoMVC1.Data;
using DemoMVC1.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DynamicAuthorization.Tests;

public class AcademicCrudQueryTests
{
    [Fact]
    public async Task CourseSearchIsCaseInsensitiveAndPagedOnTheServer()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new ApplicationDbContext(options);
        await context.Database.EnsureCreatedAsync();
        context.Courses.AddRange(Enumerable.Range(1, 7).Select(number => new Course
        {
            CourseCode = $"MATH{number:00}",
            CourseName = $"Math Fundamentals {number}",
            Credits = 3
        }));
        context.Courses.Add(new Course
        {
            CourseCode = "HIST01",
            CourseName = "History",
            Credits = 2
        });
        await context.SaveChangesAsync();

        var controller = new CourseController(context)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

        var firstPageResult = Assert.IsType<ViewResult>(
            await controller.Index("mAtH", page: 1, pageSize: 5));
        var firstPage = Assert.IsType<PagedListViewModel<Course>>(firstPageResult.Model);
        Assert.Equal(7, firstPage.TotalCount);
        Assert.Equal(5, firstPage.Items.Count);
        Assert.Equal(2, firstPage.TotalPages);

        var secondPageResult = Assert.IsType<ViewResult>(
            await controller.Index("mAtH", page: 2, pageSize: 5));
        var secondPage = Assert.IsType<PagedListViewModel<Course>>(secondPageResult.Model);
        Assert.Equal(2, secondPage.Items.Count);
        Assert.All(secondPage.Items, course =>
            Assert.Contains("Math", course.CourseName, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task CourseIndexReturnsPartialForAjaxRequests()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new ApplicationDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers["X-Requested-With"] = "XMLHttpRequest";
        var controller = new CourseController(context)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        var result = Assert.IsType<PartialViewResult>(
            await controller.Index(searchTerm: null, page: 1, pageSize: 10));
        Assert.Equal("_List", result.ViewName);
    }
}
