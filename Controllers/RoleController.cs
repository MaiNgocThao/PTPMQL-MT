using DemoMVC1.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace DemoMVC1.Controllers
{
    [Authorize(Roles = "Admin")]
    public class RoleController(
        RoleManager<IdentityRole> roleManager,
        UserManager<IdentityUser> userManager) : Controller
    {
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var roles = roleManager.Roles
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
        public IActionResult Create()
        {
            return View(new RoleViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(RoleViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            model.Name = model.Name.Trim();
            if (await roleManager.RoleExistsAsync(model.Name))
            {
                ModelState.AddModelError(
                    nameof(model.Name),
                    "Tên role đã tồn tại.");
                return View(model);
            }

            var result = await roleManager.CreateAsync(
                new IdentityRole(model.Name));
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(model);
            }

            TempData["RoleMessage"] = $"Đã thêm role '{model.Name}'.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(string? id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return NotFound();
            }

            var role = await roleManager.FindByIdAsync(id);
            if (role == null)
            {
                return NotFound();
            }

            return View(new RoleViewModel
            {
                Id = role.Id,
                Name = role.Name ?? string.Empty
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, RoleViewModel model)
        {
            if (id != model.Id)
            {
                return NotFound();
            }

            var role = await roleManager.FindByIdAsync(id);
            if (role == null)
            {
                return NotFound();
            }

            model.Name = model.Name.Trim();
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var duplicate = await roleManager.FindByNameAsync(model.Name);
            if (duplicate != null && duplicate.Id != id)
            {
                ModelState.AddModelError(
                    nameof(model.Name),
                    "Tên role đã tồn tại.");
                return View(model);
            }

            role.Name = model.Name;
            var result = await roleManager.UpdateAsync(role);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(model);
            }

            TempData["RoleMessage"] =
                $"Đã đổi tên role thành '{model.Name}'.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Delete(string? id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return NotFound();
            }

            var role = await roleManager.FindByIdAsync(id);
            if (role == null)
            {
                return NotFound();
            }

            var users = await userManager.GetUsersInRoleAsync(role.Name!);

            ViewBag.AssignedUserCount = users.Count;
            return View(new RoleViewModel
            {
                Id = role.Id,
                Name = role.Name ?? string.Empty
            });
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var role = await roleManager.FindByIdAsync(id);
            if (role == null)
            {
                return NotFound();
            }

            var result = await roleManager.DeleteAsync(role);
            if (!result.Succeeded)
            {
                TempData["RoleError"] =
                    "Không thể xóa role: " +
                    string.Join("; ", result.Errors.Select(error => error.Description));
                return RedirectToAction(nameof(Index));
            }

            TempData["RoleMessage"] = $"Đã xóa role '{role.Name}'.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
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
                .OrderBy(role => role.Name)
                .Select(role => new RoleCheckboxViewModel
                {
                    RoleName = role.Name ?? string.Empty,
                    Selected = userRoles.Contains(role.Name)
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

            var currentRoles = await userManager.GetRolesAsync(user);
            var requestedRoles = selectedRoles ?? [];

            var rolesToAdd = requestedRoles
                .Except(currentRoles)
                .ToList();
            var rolesToRemove = currentRoles
                .Except(requestedRoles)
                .ToList();

            if (rolesToAdd.Count > 0)
            {
                var addResult = await userManager.AddToRolesAsync(
                    user,
                    rolesToAdd);
                if (!addResult.Succeeded)
                {
                    TempData["RoleError"] =
                        "Không thể thêm role: " +
                        string.Join("; ", addResult.Errors.Select(error => error.Description));
                    return RedirectToAction(nameof(ManageUserRoles), new { userId });
                }
            }

            if (rolesToRemove.Count > 0)
            {
                var removeResult = await userManager.RemoveFromRolesAsync(
                    user,
                    rolesToRemove);
                if (!removeResult.Succeeded)
                {
                    TempData["RoleError"] =
                        "Không thể bỏ role: " +
                        string.Join("; ", removeResult.Errors.Select(error => error.Description));
                    return RedirectToAction(nameof(ManageUserRoles), new { userId });
                }
            }

            TempData["RoleMessage"] =
                $"Đã cập nhật role cho '{user.Email ?? user.UserName}'.";
            return RedirectToAction(nameof(Index));
        }
    }
}
