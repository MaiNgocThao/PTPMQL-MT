using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace DemoMVC1.Security
{
    public static class RbacSeeder
    {
        private sealed record PermissionDefinition(
            string Code,
            string Name,
            string[] Roles);

        private static readonly string[] FixedRoles =
        [
            "Admin",
            "AcademicStaff",
            "Lecturer",
            "Student"
        ];

        private static readonly PermissionDefinition[] PermissionDefinitions =
        [
            new(PermissionCodes.UsersManage, "Quản lý tài khoản", ["Admin"]),
            new(PermissionCodes.RolesManage, "Quản lý vai trò", ["Admin"]),
            new(PermissionCodes.PermissionsManage, "Quản lý quyền", ["Admin"]),
            new(PermissionCodes.LecturerAssignmentsManage, "Phân công giảng viên", ["Admin", "AcademicStaff"]),
            new(PermissionCodes.StudentsRead, "Xem danh sách sinh viên", ["Admin", "AcademicStaff"]),
            new(PermissionCodes.StudentsCreate, "Thêm sinh viên", ["Admin", "AcademicStaff"]),
            new(PermissionCodes.StudentsUpdate, "Cập nhật sinh viên", ["Admin", "AcademicStaff"]),
            new(PermissionCodes.StudentsDelete, "Xóa sinh viên", ["Admin", "AcademicStaff"]),
            new(PermissionCodes.StudentsReadSelf, "Xem hồ sơ cá nhân", ["Student"]),
            new(PermissionCodes.FacultiesRead, "Xem khoa", ["Admin", "AcademicStaff", "Lecturer"]),
            new(PermissionCodes.FacultiesCreate, "Thêm khoa", ["Admin", "AcademicStaff"]),
            new(PermissionCodes.FacultiesUpdate, "Cập nhật khoa", ["Admin", "AcademicStaff"]),
            new(PermissionCodes.FacultiesDelete, "Xóa khoa", ["Admin", "AcademicStaff"]),
            new(PermissionCodes.GradesRead, "Xem điểm", ["Admin", "AcademicStaff", "Lecturer"]),
            new(PermissionCodes.GradesCreate, "Nhập điểm", ["Admin", "AcademicStaff", "Lecturer"]),
            new(PermissionCodes.GradesUpdate, "Cập nhật điểm", ["Admin", "AcademicStaff", "Lecturer"]),
            new(PermissionCodes.GradesDelete, "Xóa điểm", ["Admin", "AcademicStaff"]),
            new(PermissionCodes.GradesReadSelf, "Xem điểm cá nhân", ["Student"]),
            new(PermissionCodes.CoursesManage, "Quản lý môn học", ["Admin", "AcademicStaff"]),
            new(PermissionCodes.ClassesManage, "Quản lý lớp học", ["Admin", "AcademicStaff"]),
            new(PermissionCodes.ExamsManage, "Quản lý lịch thi", ["Admin", "AcademicStaff"]),
            new(PermissionCodes.ExamsReadSelf, "Tra cứu lịch thi cá nhân", ["Student"]),
            new(PermissionCodes.ReportsRead, "Xem thống kê và báo cáo", ["Admin", "AcademicStaff"]),
            new(PermissionCodes.ProductsRead, "Xem sản phẩm", ["Admin", "AcademicStaff"]),
            new(PermissionCodes.ProductsCreate, "Thêm sản phẩm", ["Admin"]),
            new(PermissionCodes.ProductsUpdate, "Cập nhật sản phẩm", ["Admin"]),
            new(PermissionCodes.ProductsDelete, "Xóa sản phẩm", ["Admin"]),
            new(PermissionCodes.LessonsRead, "Xem bài học", ["Admin", "AcademicStaff", "Lecturer", "Student"])
        ];

        public static async Task SeedAsync(IServiceProvider services)
        {
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = services.GetRequiredService<UserManager<IdentityUser>>();
            var context = services.GetRequiredService<ApplicationDbContext>();
            var configuration = services.GetRequiredService<IConfiguration>();

            await MigrateLegacyUserRoleAsync(roleManager, userManager);
            foreach (var roleName in FixedRoles)
            {
                if (!await roleManager.RoleExistsAsync(roleName))
                {
                    var createResult = await roleManager.CreateAsync(
                        new IdentityRole(roleName));
                    EnsureSucceeded(createResult, $"tạo role {roleName}");
                }
            }

            await SeedPermissionsAsync(context, roleManager);
            await EnsureAdminAsync(userManager, configuration);
            await services.GetRequiredService<DemoAccountService>().SeedAsync();
        }

        private static async Task MigrateLegacyUserRoleAsync(
            RoleManager<IdentityRole> roleManager,
            UserManager<IdentityUser> userManager)
        {
            var legacyRole = await roleManager.FindByNameAsync("User");
            if (legacyRole == null)
            {
                return;
            }

            var studentRole = await roleManager.FindByNameAsync("Student");
            if (studentRole == null)
            {
                legacyRole.Name = "Student";
                legacyRole.NormalizedName = "STUDENT";
                var updateResult = await roleManager.UpdateAsync(legacyRole);
                EnsureSucceeded(updateResult, "đổi role User thành Student");
                return;
            }

            var users = await userManager.GetUsersInRoleAsync("User");
            foreach (var user in users)
            {
                if (!await userManager.IsInRoleAsync(user, "Student"))
                {
                    var addResult = await userManager.AddToRoleAsync(user, "Student");
                    EnsureSucceeded(addResult, "chuyển user sang role Student");
                }

                var removeResult = await userManager.RemoveFromRoleAsync(user, "User");
                EnsureSucceeded(removeResult, "xóa gán role User cũ");
            }

            var deleteResult = await roleManager.DeleteAsync(legacyRole);
            EnsureSucceeded(deleteResult, "xóa role User cũ");
        }

        private static async Task SeedPermissionsAsync(
            ApplicationDbContext context,
            RoleManager<IdentityRole> roleManager)
        {
            var roles = await roleManager.Roles.ToDictionaryAsync(
                role => role.Name!,
                role => role.Id);

            foreach (var definition in PermissionDefinitions)
            {
                var permission = await context.Permissions
                    .SingleOrDefaultAsync(item => item.Code == definition.Code);
                var isNewPermission = permission == null;

                if (permission == null)
                {
                    permission = new Permission
                    {
                        Code = definition.Code,
                        Name = definition.Name
                    };
                    context.Permissions.Add(permission);
                    await context.SaveChangesAsync();
                }

                if (!isNewPermission)
                {
                    continue;
                }

                foreach (var roleName in definition.Roles)
                {
                    if (!roles.TryGetValue(roleName, out var roleId))
                    {
                        throw new InvalidOperationException(
                            $"Không tìm thấy role '{roleName}' khi gán quyền.");
                    }

                    context.RolePermissions.Add(new RolePermission
                    {
                        RoleId = roleId,
                        PermissionId = permission.Id
                    });
                }
            }

            await context.SaveChangesAsync();
        }

        private static async Task EnsureAdminAsync(
            UserManager<IdentityUser> userManager,
            IConfiguration configuration)
        {
            const string adminEmail = "admin@demomvc1.local";
            var adminUser = await userManager.FindByEmailAsync(adminEmail);
            if (adminUser == null)
            {
                var bootstrapPassword = configuration["Identity:BootstrapAdminPassword"];
                if (string.IsNullOrWhiteSpace(bootstrapPassword))
                {
                    throw new InvalidOperationException(
                        "Set Identity:BootstrapAdminPassword through a secret configuration provider before creating the bootstrap Admin account.");
                }

                adminUser = new IdentityUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    EmailConfirmed = true
                };

                var createResult = await userManager.CreateAsync(
                    adminUser,
                    bootstrapPassword);
                EnsureSucceeded(createResult, "tạo tài khoản Admin");
            }

            if (!await userManager.IsInRoleAsync(adminUser, "Admin"))
            {
                var roleResult = await userManager.AddToRoleAsync(adminUser, "Admin");
                EnsureSucceeded(roleResult, "gán role Admin");
            }
        }

        private static void EnsureSucceeded(
            IdentityResult result,
            string operation)
        {
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Không thể {operation}: " +
                    string.Join("; ", result.Errors.Select(error => error.Description)));
            }
        }
    }
}
