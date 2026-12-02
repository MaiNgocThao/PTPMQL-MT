using DemoMVC1.Models;
using DemoMVC1.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace DemoMVC1.Controllers
{
    [Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.RolesManage)]
    public class RoleController(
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
            var roles = roleManager.Roles
                .Where(role => FixedRoles.Contains(role.Name!))
                .OrderBy(role => role.Name)
                .Select(role => new RoleViewModel
                {
                    Id = role.Id,
                    Name = role.Name ?? string.Empty
                })
                .ToList();

            var users = userManager.Users
                .OrderBy(user => user.Email)
                .ToList();
            ViewBag.Users = users;

            return View(roles);
        }

        [HttpGet]
        [Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.UsersManage)]
        public async Task<IActionResult> ManageUserRoles(string? userId)
        {
            if (string.IsNullOrEmpty(userId))
            {
                return NotFound();
            }

            var user = await userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound();
            }

            var userRoles = await userManager.GetRolesAsync(user);
            var roles = roleManager.Roles
                .Where(role => FixedRoles.Contains(role.Name!))
                .OrderBy(role => role.Name)
                .Select(role => new RoleCheckboxViewModel
                {
                    RoleName = role.Name ?? string.Empty,
                    Selected = userRoles.Contains(role.Name ?? string.Empty)
                })
                .ToList();

            return View(new UserRoleViewModel
            {
                UserId = user.Id,
                Email = user.Email ?? string.Empty,
                UserName = user.UserName ?? string.Empty,
                Roles = roles
            });
        }

        [HttpPost]
        [Authorize(Policy = PermissionCodes.Prefix + PermissionCodes.UsersManage)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ManageUserRoles(
            string userId,
            List<string>? selectedRoles)
        {
            var user = await userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound();
            }

            if (user.Id == userManager.GetUserId(User))
            {
                return Forbid();
            }

            var requestedRoles = selectedRoles ?? [];
            if (requestedRoles.Distinct(StringComparer.Ordinal).Count() != requestedRoles.Count ||
                requestedRoles.Any(role => !FixedRoles.Contains(role, StringComparer.Ordinal)))
            {
                return BadRequest("Chỉ được gán một trong bốn role hệ thống.");
            }

            var currentRoles = await userManager.GetRolesAsync(user);
            var rolesToAdd = requestedRoles.Except(currentRoles).ToList();
            var rolesToRemove = currentRoles.Except(requestedRoles).ToList();

            if (rolesToAdd.Count > 0)
            {
                var addResult = await userManager.AddToRolesAsync(user, rolesToAdd);
                if (!addResult.Succeeded)
                {
                    return IdentityFailure(addResult, "Không thể thêm role.");
                }
            }

            if (rolesToRemove.Count > 0)
            {
                var removeResult = await userManager.RemoveFromRolesAsync(user, rolesToRemove);
                if (!removeResult.Succeeded)
                {
                    return IdentityFailure(removeResult, "Không thể bỏ role.");
                }
            }

            TempData["RoleMessage"] =
                $"Đã cập nhật role cho '{user.Email ?? user.UserName}'.";
            return RedirectToAction(nameof(Index));
        }

        private IActionResult IdentityFailure(
            IdentityResult result,
            string message)
        {
            TempData["RoleError"] = message + " " +
                string.Join("; ", result.Errors.Select(error => error.Description));
            return RedirectToAction(nameof(Index));
        }
    }
}
