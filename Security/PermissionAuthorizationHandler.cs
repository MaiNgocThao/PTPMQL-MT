using System.Security.Claims;
using DemoMVC1.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Security
{
    public sealed class PermissionAuthorizationHandler(
        ApplicationDbContext context)
        : AuthorizationHandler<PermissionRequirement>
    {
        protected override async Task HandleRequirementAsync(
            AuthorizationHandlerContext authorizationContext,
            PermissionRequirement requirement)
        {
            var userId = authorizationContext.User.FindFirstValue(
                ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return;
            }

            var hasPermission = await context.UserRoles
                .Where(userRole => userRole.UserId == userId)
                .Join(
                    context.RolePermissions,
                    userRole => userRole.RoleId,
                    rolePermission => rolePermission.RoleId,
                    (_, rolePermission) => rolePermission)
                .AnyAsync(rolePermission =>
                    rolePermission.Permission.Code == requirement.PermissionCode);

            if (hasPermission)
            {
                authorizationContext.Succeed(requirement);
            }
        }
    }
}
