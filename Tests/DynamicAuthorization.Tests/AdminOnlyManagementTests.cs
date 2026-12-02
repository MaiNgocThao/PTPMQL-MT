using System.Reflection;
using DemoMVC1.Controllers;
using DemoMVC1.Data;
using DemoMVC1.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DynamicAuthorization.Tests;

public class AdminOnlyManagementTests
{
    [Theory]
    [InlineData(typeof(UserManagementController), "users.manage")]
    [InlineData(typeof(RoleController), "roles.manage")]
    [InlineData(typeof(PermissionController), "permissions.manage")]
    public void ManagementControllersRequireAdminAndTheirDynamicPermission(
        Type controllerType,
        string permissionCode)
    {
        var authorization = controllerType.GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authorization);
        Assert.Equal("Admin", authorization!.Roles);
        Assert.Equal($"Permission:{permissionCode}", authorization.Policy);
    }

    [Fact]
    public async Task LockedAdminDoesNotCountAsAnotherActiveAdmin()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<IdentityUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await context.Database.EnsureCreatedAsync();

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        Assert.True((await roleManager.CreateAsync(new IdentityRole("Admin"))).Succeeded);
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var activeAdmin = NewAdmin("active@example.test");
        var lockedAdmin = NewAdmin("locked@example.test");
        Assert.True((await userManager.CreateAsync(activeAdmin, "AdminPass!234")).Succeeded);
        Assert.True((await userManager.CreateAsync(lockedAdmin, "AdminPass!234")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(activeAdmin, "Admin")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(lockedAdmin, "Admin")).Succeeded);
        Assert.True((await userManager.SetLockoutEnabledAsync(lockedAdmin, true)).Succeeded);
        Assert.True((await userManager.SetLockoutEndDateAsync(
            lockedAdmin,
            DateTimeOffset.UtcNow.AddDays(1))).Succeeded);

        Assert.False(await AdminAccountSafety.HasAnotherActiveAdminAsync(
            userManager,
            activeAdmin.Id));

        Assert.True((await userManager.SetLockoutEndDateAsync(lockedAdmin, null)).Succeeded);
        Assert.True(await AdminAccountSafety.HasAnotherActiveAdminAsync(
            userManager,
            activeAdmin.Id));
    }

    private static IdentityUser NewAdmin(string email) => new()
    {
        UserName = email,
        Email = email,
        EmailConfirmed = true
    };
}
