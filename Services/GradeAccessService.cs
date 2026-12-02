using DemoMVC1.Data;
using DemoMVC1.Models;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Services;

public sealed class GradeAccessService(ApplicationDbContext context)
{
    public async Task<bool> HasGlobalGradeAccessAsync(string userId)
    {
        return await context.UserRoles
            .Where(userRole => userRole.UserId == userId)
            .Join(
                context.Roles,
                userRole => userRole.RoleId,
                role => role.Id,
                (_, role) => role.Name)
            .AnyAsync(roleName => roleName == "Admin" || roleName == "AcademicStaff");
    }

    public async Task<IReadOnlyList<int>> GetAccessibleClassIdsAsync(string userId)
    {
        if (await HasGlobalGradeAccessAsync(userId))
        {
            return await context.CourseClasses
                .Select(courseClass => courseClass.ClassId)
                .ToListAsync();
        }

        if (!await IsInRoleAsync(userId, "Lecturer"))
        {
            return [];
        }

        return await context.LecturerAssignments
            .Where(assignment => assignment.LecturerUserId == userId)
            .Select(assignment => assignment.ClassId)
            .ToListAsync();
    }

    public async Task<bool> CanManageClassAsync(string userId, int classId)
    {
        if (await HasGlobalGradeAccessAsync(userId))
        {
            return await context.CourseClasses
                .AnyAsync(courseClass => courseClass.ClassId == classId);
        }

        return await IsInRoleAsync(userId, "Lecturer") &&
            await context.LecturerAssignments.AnyAsync(
                assignment => assignment.LecturerUserId == userId &&
                              assignment.ClassId == classId);
    }

    private Task<bool> IsInRoleAsync(string userId, string roleName)
    {
        return context.UserRoles
            .Where(userRole => userRole.UserId == userId)
            .Join(
                context.Roles,
                userRole => userRole.RoleId,
                role => role.Id,
                (_, role) => role.Name)
            .AnyAsync(name => name == roleName);
    }
}
