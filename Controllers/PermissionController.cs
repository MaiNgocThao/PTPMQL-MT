using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Controllers
{
    [Authorize(Roles = "Admin", Policy = PermissionCodes.Prefix + PermissionCodes.PermissionsManage)]
    public class PermissionController(
        ApplicationDbContext context,
        RoleManager<IdentityRole> roleManager,
        UserManager<IdentityUser> userManager) : Controller
    {
        private static readonly string[] FixedRoles =
        [
            "Admin",
            "AcademicStaff",
            "Lecturer",
            "Student"
        ];

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var permissions = await context.Permissions
                .AsNoTracking()
                .OrderBy(permission => permission.Code)
                .Select(permission => new PermissionViewModel
                {
                    Id = permission.Id,
                    Code = permission.Code,
                    Name = permission.Name,
                    Description = permission.Description
                })
                .ToListAsync();

            return View(permissions);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View(new PermissionViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(PermissionViewModel model)
        {
            model.Code = model.Code.Trim();
            model.Name = model.Name.Trim();

            if (await context.Permissions.AnyAsync(
                    permission => permission.Code == model.Code))
            {
                ModelState.AddModelError(
                    nameof(model.Code),
                    "Mã Permission đã tồn tại.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            context.Permissions.Add(new Permission
            {
                Code = model.Code,
                Name = model.Name,
                Description = model.Description?.Trim()
            });
            await context.SaveChangesAsync();

            TempData["PermissionMessage"] =
                $"Đã thêm Permission '{model.Code}'.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var permission = await context.Permissions
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.Id == id);
            if (permission == null)
            {
                return NotFound();
            }

            return View(new PermissionViewModel
            {
                Id = permission.Id,
                Code = permission.Code,
                Name = permission.Name,
                Description = permission.Description
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, PermissionViewModel model)
        {
            if (id != model.Id)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var permission = await context.Permissions.FindAsync(id);
            if (permission == null)
            {
                return NotFound();
            }

            permission.Name = model.Name.Trim();
            permission.Description = model.Description?.Trim();
            await context.SaveChangesAsync();

            TempData["PermissionMessage"] =
                $"Đã cập nhật Permission '{permission.Code}'.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var permission = await context.Permissions
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.Id == id);
            if (permission == null)
            {
                return NotFound();
            }

            ViewBag.RoleCount = await context.RolePermissions
                .CountAsync(item => item.PermissionId == id);
            ViewBag.IsBuiltIn = PermissionCodes.IsBuiltIn(permission.Code);
            return View(new PermissionViewModel
            {
                Id = permission.Id,
                Code = permission.Code,
                Name = permission.Name
            });
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var permission = await context.Permissions.FindAsync(id);
            if (permission == null)
            {
                return NotFound();
            }

            if (PermissionCodes.IsBuiltIn(permission.Code))
            {
                return Forbid();
            }

            context.Permissions.Remove(permission);
            await context.SaveChangesAsync();
            TempData["PermissionMessage"] =
                $"Đã xóa Permission '{permission.Code}' và các gán liên quan.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> ManageRole(string? roleId)
        {
            if (string.IsNullOrEmpty(roleId))
            {
                return NotFound();
            }

            var role = await roleManager.FindByIdAsync(roleId);
            if (role == null || !FixedRoles.Contains(role.Name!, StringComparer.Ordinal))
            {
                return NotFound();
            }

            var assignedPermissionIds = await context.RolePermissions
                .Where(item => item.RoleId == roleId)
                .Select(item => item.PermissionId)
                .ToListAsync();

            var permissions = await context.Permissions
                .AsNoTracking()
                .OrderBy(permission => permission.Code)
                .Select(permission => new PermissionCheckboxViewModel
                {
                    PermissionId = permission.Id,
                    Code = permission.Code,
                    Name = permission.Name,
                    Selected = assignedPermissionIds.Contains(permission.Id)
                })
                .ToListAsync();

            return View(new RolePermissionViewModel
            {
                RoleId = role.Id,
                RoleName = role.Name!,
                Permissions = permissions
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ManageRole(
            string roleId,
            List<int>? selectedPermissionIds)
        {
            var role = await roleManager.FindByIdAsync(roleId);
            if (role == null || !FixedRoles.Contains(role.Name!, StringComparer.Ordinal))
            {
                return NotFound();
            }

            var requestedIds = selectedPermissionIds ?? [];
            if (requestedIds.Distinct().Count() != requestedIds.Count)
            {
                return BadRequest("Danh sách Permission không hợp lệ.");
            }

            var existingIds = await context.Permissions
                .Where(permission => requestedIds.Contains(permission.Id))
                .Select(permission => permission.Id)
                .ToListAsync();
            if (existingIds.Count != requestedIds.Count)
            {
                return BadRequest("Một hoặc nhiều Permission không tồn tại.");
            }

            var actorId = userManager.GetUserId(User);
            var actorRoleIds = actorId == null
                ? []
                : await context.UserRoles
                    .Where(userRole => userRole.UserId == actorId)
                    .Select(userRole => userRole.RoleId)
                    .ToListAsync();
            var currentlyAssignedIds = await context.RolePermissions
                .Where(item => item.RoleId == roleId)
                .Select(item => item.PermissionId)
                .ToListAsync();
            var permissionsToAdd = requestedIds
                .Except(currentlyAssignedIds)
                .ToList();

            if (actorRoleIds.Contains(roleId) && permissionsToAdd.Count > 0)
            {
                return Forbid();
            }

            var rolePermissionsToRemove = await context.RolePermissions
                .Where(item =>
                    item.RoleId == roleId &&
                    !requestedIds.Contains(item.PermissionId))
                .ToListAsync();
            context.RolePermissions.RemoveRange(rolePermissionsToRemove);

            foreach (var permissionId in permissionsToAdd)
            {
                context.RolePermissions.Add(new RolePermission
                {
                    RoleId = roleId,
                    PermissionId = permissionId
                });
            }

            await context.SaveChangesAsync();
            TempData["PermissionMessage"] =
                $"Đã cập nhật Permission cho role '{role.Name}'.";
            return RedirectToAction(nameof(Index));
        }
    }
}
