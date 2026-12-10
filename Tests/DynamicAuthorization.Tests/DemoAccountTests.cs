using System.Security.Claims;
using DemoMVC1.Controllers;
using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using DemoMVC1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace DynamicAuthorization.Tests;

public class DemoAccountTests
{
    private static readonly (string Key, string Role, string Email)[] DemoUsers =
    [
        ("admin", "Admin", "demo-admin@demomvc1.local"),
        ("academicstaff", "AcademicStaff", "demo-academicstaff@demomvc1.local"),
        ("lecturer", "Lecturer", "demo-lecturer@demomvc1.local"),
        ("student", "Student", "demo-student@demomvc1.local")
    ];

    private static readonly IReadOnlyDictionary<string, string> DemoPasswords =
        DemoUsers.ToDictionary(user => user.Key, _ => $"{Guid.NewGuid():N}!aA1");
    private static readonly string BootstrapAdminPassword = $"{Guid.NewGuid():N}!aA1";

    [Fact]
    public void DashboardDisplaysTheDashboardForTheIdentityRole()
    {
        foreach (var demo in DemoUsers)
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.Role, demo.Role),
                    new Claim(DemoAccountService.DemoClaimType, "true")
                ],
                "test"));
            var controller = new DashboardController
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = principal }
                }
            };

            var result = Assert.IsType<ViewResult>(controller.Index());
            var model = Assert.IsType<DashboardViewModel>(result.Model);

            Assert.Equal(demo.Role, model.Role);
            Assert.True(model.IsDemoAccount);
        }
    }

    [Fact]
    public async Task DevelopmentSeederCreatesRealRolesLinkedStudentAndLecturerAndSupportsIdentitySignIn()
    {
        await using var testHost = await CreateHostAsync(Environments.Development, demoAccountsEnabled: false);
        await RbacSeeder.SeedAsync(testHost.Scope.ServiceProvider);
        await RbacSeeder.SeedAsync(testHost.Scope.ServiceProvider);

        var userManager = testHost.Scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var context = testHost.Scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        testHost.Scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext =
            new DefaultHttpContext { RequestServices = testHost.Scope.ServiceProvider };
        foreach (var demo in DemoUsers)
        {
            var user = await userManager.FindByEmailAsync(demo.Email);
            Assert.NotNull(user);
            Assert.True(user!.EmailConfirmed);
            Assert.Equal(new[] { demo.Role }, await userManager.GetRolesAsync(user));
            Assert.Contains(
                await userManager.GetClaimsAsync(user),
                claim => claim.Type == DemoAccountService.DemoClaimType && claim.Value == "true");
            Assert.True(await userManager.CheckPasswordAsync(user, DemoPasswords[demo.Key]));

            var service = testHost.Scope.ServiceProvider.GetRequiredService<DemoAccountService>();
            var result = await service.SignInAsync(demo.Key);
            Assert.True(result.Succeeded);
        }

        var studentUser = (await userManager.FindByEmailAsync("demo-student@demomvc1.local"))!;
        var lecturerUser = (await userManager.FindByEmailAsync("demo-lecturer@demomvc1.local"))!;
        var student = await context.Students.SingleAsync(item => item.IdentityUserId == studentUser.Id);
        var courseClass = await context.CourseClasses.SingleAsync(item => item.ClassCode == "DEMO-2026-1");

        Assert.Equal("DEMO0001", student.StudentCode);
        Assert.True(await context.ClassEnrollments.AnyAsync(item =>
            item.ClassId == courseClass.ClassId && item.StudentCode == student.StudentCode));
        Assert.True(await context.StudentScores.AnyAsync(item =>
            item.ClassId == courseClass.ClassId && item.StudentCode == student.StudentCode));
        Assert.True(await context.ExamSchedules.AnyAsync(item => item.ClassId == courseClass.ClassId));
        Assert.True(await context.LecturerAssignments.AnyAsync(item =>
            item.ClassId == courseClass.ClassId && item.LecturerUserId == lecturerUser.Id));
        Assert.Equal(4, await userManager.Users.CountAsync(user =>
            user.Email != "admin@demomvc1.local" && user.Email!.StartsWith("demo-")));
    }

    [Fact]
    public async Task SeededRolesGrantOnlyTheirIntendedDynamicControllerPermissions()
    {
        await using var testHost = await CreateHostAsync(Environments.Development, demoAccountsEnabled: false);
        await RbacSeeder.SeedAsync(testHost.Scope.ServiceProvider);
        var userManager = testHost.Scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var context = testHost.Scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var handler = new PermissionAuthorizationHandler(context);

        Assert.True(await IsAuthorizedAsync(
            handler,
            (await userManager.FindByEmailAsync("demo-academicstaff@demomvc1.local"))!,
            PermissionCodes.CoursesManage));
        Assert.True(await IsAuthorizedAsync(
            handler,
            (await userManager.FindByEmailAsync("demo-lecturer@demomvc1.local"))!,
            PermissionCodes.GradesRead));
        Assert.False(await IsAuthorizedAsync(
            handler,
            (await userManager.FindByEmailAsync("demo-lecturer@demomvc1.local"))!,
            PermissionCodes.CoursesManage));
        Assert.True(await IsAuthorizedAsync(
            handler,
            (await userManager.FindByEmailAsync("demo-student@demomvc1.local"))!,
            PermissionCodes.GradesReadSelf));
        Assert.False(await IsAuthorizedAsync(
            handler,
            (await userManager.FindByEmailAsync("demo-student@demomvc1.local"))!,
            PermissionCodes.StudentsRead));

        Assert.Equal(
            PermissionCodes.Prefix + PermissionCodes.GradesRead,
            typeof(StudentScoreController).GetCustomAttributes(typeof(AuthorizeAttribute), true)
                .Cast<AuthorizeAttribute>()
                .Single()
                .Policy);
        Assert.Equal("Admin", typeof(UserManagementController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>()
            .Single()
            .Roles);
        Assert.Contains(
            typeof(StudentPortalController).GetMethod(nameof(StudentPortalController.Grades))!
                .GetCustomAttributes(typeof(AuthorizeAttribute), true)
                .Cast<AuthorizeAttribute>(),
            attribute => attribute.Policy == PermissionCodes.Prefix + PermissionCodes.GradesReadSelf);
    }

    [Fact]
    public async Task ProductionDoesNotSeedOrAllowDemoAccountsWithoutExplicitEnablement()
    {
        await using var testHost = await CreateHostAsync(Environments.Production, demoAccountsEnabled: false);
        await RbacSeeder.SeedAsync(testHost.Scope.ServiceProvider);

        var service = testHost.Scope.ServiceProvider.GetRequiredService<DemoAccountService>();
        var userManager = testHost.Scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

        Assert.False(service.IsAvailable);
        Assert.Null(await userManager.FindByEmailAsync("demo-admin@demomvc1.local"));
        Assert.False((await service.SignInAsync("admin")).Succeeded);
    }

    [Fact]
    public async Task DemoAccountsCannotWriteDataOrConfirmIdentityChangesButCanLogoutAndSwitch()
    {
        var filter = new DemoAccountReadOnlyFilter();

        var deniedWrite = await RunFilterAsync(filter, "Admin", "Create", HttpMethods.Post);
        Assert.IsType<ForbidResult>(deniedWrite.Result);
        Assert.False(deniedWrite.NextExecuted);

        var deniedIdentityGet = await RunFilterAsync(filter, "Account", "ConfirmEmailChange", HttpMethods.Get);
        Assert.IsType<ForbidResult>(deniedIdentityGet.Result);

        var deniedDeleteGet = await RunFilterAsync(filter, "CourseClass", "Delete", HttpMethods.Get);
        Assert.IsType<ForbidResult>(deniedDeleteGet.Result);

        var allowedRead = await RunFilterAsync(filter, "CourseClass", "Index", HttpMethods.Get);
        Assert.Null(allowedRead.Result);
        Assert.True(allowedRead.NextExecuted);

        var logout = await RunFilterAsync(filter, "Account", "Logout", HttpMethods.Post);
        Assert.Null(logout.Result);
        Assert.True(logout.NextExecuted);

        var switchAccount = await RunFilterAsync(filter, "Account", "DemoLogin", HttpMethods.Post);
        Assert.Null(switchAccount.Result);
        Assert.True(switchAccount.NextExecuted);
    }

    private static async Task<bool> IsAuthorizedAsync(
        PermissionAuthorizationHandler handler,
        IdentityUser user,
        string permissionCode)
    {
        var requirement = new PermissionRequirement(permissionCode);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.Id)],
            "test"));
        var authorizationContext = new AuthorizationHandlerContext([requirement], principal, resource: null);
        await handler.HandleAsync(authorizationContext);
        return authorizationContext.HasSucceeded;
    }

    private static async Task<FilterResult> RunFilterAsync(
        DemoAccountReadOnlyFilter filter,
        string controller,
        string action,
        string method)
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(DemoAccountService.DemoClaimType, "true")],
                "test"))
        };
        httpContext.Request.Method = method;
        var routeData = new RouteData();
        routeData.Values["controller"] = controller;
        routeData.Values["action"] = action;
        var actionContext = new ActionContext(httpContext, routeData, new ActionDescriptor());
        var executing = new ActionExecutingContext(
            actionContext,
            [],
            new Dictionary<string, object?>(),
            controller: new object());
        var nextExecuted = false;

        await filter.OnActionExecutionAsync(executing, () =>
        {
            nextExecuted = true;
            return Task.FromResult(new ActionExecutedContext(actionContext, [], new object()));
        });

        return new FilterResult(executing.Result, nextExecuted);
    }

    private static async Task<TestHost> CreateHostAsync(string environmentName, bool demoAccountsEnabled)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Identity:BootstrapAdminPassword"] = BootstrapAdminPassword,
                ["DemoAccounts:Enabled"] = demoAccountsEnabled.ToString(),
                ["DemoAccounts:AdminPassword"] = DemoPasswords["admin"],
                ["DemoAccounts:AcademicStaffPassword"] = DemoPasswords["academicstaff"],
                ["DemoAccounts:LecturerPassword"] = DemoPasswords["lecturer"],
                ["DemoAccounts:StudentPassword"] = DemoPasswords["student"]
            })
            .Build();
        var environment = new TestHostEnvironment(environmentName);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.AddHttpContextAccessor();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IHostEnvironment>(environment);
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        services.AddIdentity<IdentityUser, IdentityRole>(options =>
            {
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequiredLength = 8;
                options.SignIn.RequireConfirmedAccount = true;
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();
        services.AddScoped<DemoAccountService>();
        var provider = services.BuildServiceProvider();
        var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await context.Database.EnsureCreatedAsync();
        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;
        return new TestHost(connection, provider, scope);
    }

    private sealed record FilterResult(IActionResult? Result, bool NextExecuted);

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "DemoMVC1.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class TestHost(
        SqliteConnection connection,
        ServiceProvider provider,
        IServiceScope scope) : IAsyncDisposable
    {
        private readonly IServiceScope _scope = scope;

        public IServiceScope Scope => _scope;

        public async ValueTask DisposeAsync()
        {
            _scope.Dispose();
            await provider.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
