using Microsoft.AspNetCore.Identity;

namespace DemoMVC1.Security;

public static class AdminAccountSafety
{
    public static async Task<bool> HasAnotherActiveAdminAsync(
        UserManager<IdentityUser> userManager,
        string excludedUserId)
    {
        var admins = await userManager.GetUsersInRoleAsync("Admin");
        var now = DateTimeOffset.UtcNow;

        return admins.Any(admin =>
            !string.Equals(admin.Id, excludedUserId, StringComparison.Ordinal) &&
            (!admin.LockoutEnabled ||
             admin.LockoutEnd == null ||
             admin.LockoutEnd <= now));
    }
}
