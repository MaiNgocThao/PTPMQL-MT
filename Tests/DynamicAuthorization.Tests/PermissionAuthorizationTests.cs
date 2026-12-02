using System.Security.Claims;
using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace DynamicAuthorization.Tests;

public class PermissionAuthorizationTests
{
    [Fact]
    public async Task PermissionChangesAreObservedWithoutRestartingHandler()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var role = new IdentityRole("Lecturer")
        {
            Id = "lecturer-role",
            NormalizedName = "LECTURER"
        };
        var permission = new Permission
        {
            Code = "grades.update",
            Name = "Update grades"
        };
        db.Roles.Add(role);
        db.Permissions.Add(permission);
        db.Users.Add(new IdentityUser
        {
            Id = "lecturer-user",
            UserName = "lecturer@example.test",
            NormalizedUserName = "LECTURER@EXAMPLE.TEST",
            Email = "lecturer@example.test",
            NormalizedEmail = "LECTURER@EXAMPLE.TEST"
        });
        db.UserRoles.Add(new IdentityUserRole<string>
        {
            UserId = "lecturer-user",
            RoleId = role.Id
        });
        await db.SaveChangesAsync();

        var handler = new PermissionAuthorizationHandler(db);
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, "lecturer-user")],
                "test"));

        Assert.False(await IsAuthorizedAsync(
            handler,
            principal,
            PermissionCodes.GradesUpdate));

        db.RolePermissions.Add(new RolePermission
        {
            RoleId = role.Id,
            PermissionId = permission.Id
        });
        await db.SaveChangesAsync();

        Assert.True(await IsAuthorizedAsync(
            handler,
            principal,
            PermissionCodes.GradesUpdate));

        var assignment = await db.RolePermissions.SingleAsync();
        db.RolePermissions.Remove(assignment);
        await db.SaveChangesAsync();

        Assert.False(await IsAuthorizedAsync(
            handler,
            principal,
            PermissionCodes.GradesUpdate));
    }

    [Fact]
    public async Task DynamicPolicyRequiresAuthenticationAndPermission()
    {
        var provider = new PermissionPolicyProvider(
            Options.Create(new AuthorizationOptions()));

        var policy = await provider.GetPolicyAsync(
            PermissionCodes.Prefix + PermissionCodes.StudentsRead);

        Assert.NotNull(policy);
        Assert.Contains(policy!.Requirements, requirement =>
            requirement is PermissionRequirement permissionRequirement &&
            permissionRequirement.PermissionCode == PermissionCodes.StudentsRead);
        Assert.Contains(policy.Requirements, requirement =>
            requirement is DenyAnonymousAuthorizationRequirement);
    }

    private static async Task<bool> IsAuthorizedAsync(
        PermissionAuthorizationHandler handler,
        ClaimsPrincipal principal,
        string permissionCode)
    {
        var requirement = new PermissionRequirement(permissionCode);
        var authorizationContext = new AuthorizationHandlerContext(
            [requirement],
            principal,
            resource: null);
        await handler.HandleAsync(authorizationContext);
        return authorizationContext.HasSucceeded;
    }
}
