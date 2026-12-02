using System.Security.Cryptography;
using System.Data;
using DemoMVC1.Data;
using DemoMVC1.Models;
using DemoMVC1.Security;
using DemoMVC1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Controllers;

[Authorize(Roles = "Admin", Policy = PermissionCodes.Prefix + PermissionCodes.UsersManage)]
public class UserManagementController(
    ApplicationDbContext context,
    UserManager<IdentityUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IAppEmailSender emailSender) : Controller
{
    private const int DefaultPageSize = 10;
    private static readonly int[] AllowedPageSizes = [5, 10, 20, 50];
    private static readonly string[] FixedRoles =
    [
        "Admin",
        "AcademicStaff",
        "Lecturer",
        "Student"
    ];

    [HttpGet]
    public async Task<IActionResult> Index(
        string? searchTerm,
        int page = 1,
        int pageSize = DefaultPageSize)
    {
        page = Math.Max(page, 1);
        pageSize = AllowedPageSizes.Contains(pageSize) ? pageSize : DefaultPageSize;
        searchTerm = searchTerm?.Trim();

        var usersQuery = userManager.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var pattern = $"%{EscapeLikePattern(searchTerm)}%";
            usersQuery = usersQuery.Where(user =>
                EF.Functions.Like(user.Email!, pattern, "\\") ||
                EF.Functions.Like(user.UserName!, pattern, "\\"));
        }

        var totalCount = await usersQuery.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        page = totalPages == 0 ? 1 : Math.Min(page, totalPages);
        var users = await usersQuery
            .OrderBy(user => user.Email)
            .ThenBy(user => user.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var items = new List<UserListItemViewModel>(users.Count);
        foreach (var user in users)
        {
            var roles = await userManager.GetRolesAsync(user);
            items.Add(new UserListItemViewModel
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                UserName = user.UserName ?? string.Empty,
                Roles = string.Join(", ", roles.Where(FixedRoles.Contains)),
                IsLocked = user.LockoutEnd > DateTimeOffset.UtcNow
            });
        }

        return View(new UserListViewModel
        {
            Users = items,
            SearchTerm = searchTerm,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        var roles = await userManager.GetRolesAsync(user);
        var studentCode = await context.Students
            .AsNoTracking()
            .Where(student => student.IdentityUserId == user.Id)
            .Select(student => student.StudentCode)
            .SingleOrDefaultAsync();

        return View(new UserDetailsViewModel
        {
            Id = user.Id,
            Email = user.Email ?? string.Empty,
            UserName = user.UserName ?? string.Empty,
            PhoneNumber = user.PhoneNumber,
            Roles = string.Join(", ", roles.Where(FixedRoles.Contains)),
            StudentCode = studentCode,
            LockoutEnd = user.LockoutEnd,
            IsLocked = user.LockoutEnd > DateTimeOffset.UtcNow,
            EmailConfirmed = user.EmailConfirmed
        });
    }

    [HttpGet]
    public IActionResult Create() => View(new InviteUserViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(InviteUserViewModel model)
    {
        model.Email = model.Email.Trim();
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (await userManager.FindByEmailAsync(model.Email) != null)
        {
            ModelState.AddModelError(nameof(model.Email), "Email này đã được sử dụng.");
            return View(model);
        }

        var user = new IdentityUser
        {
            UserName = model.Email,
            Email = model.Email,
            EmailConfirmed = false,
            LockoutEnabled = true
        };
        var temporaryPassword =
            Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)) + "!Aa1";

        await using var transaction =
            await context.Database.BeginTransactionAsync();
        var createResult = await userManager.CreateAsync(user, temporaryPassword);
        if (!createResult.Succeeded)
        {
            AddIdentityErrors(createResult);
            return View(model);
        }

        if (!await roleManager.RoleExistsAsync("Student"))
        {
            await userManager.DeleteAsync(user);
            ModelState.AddModelError(string.Empty, "Role Student chưa được khởi tạo.");
            return View(model);
        }

        var roleResult = await userManager.AddToRoleAsync(user, "Student");
        if (!roleResult.Succeeded)
        {
            await userManager.DeleteAsync(user);
            AddIdentityErrors(roleResult);
            return View(model);
        }

        await transaction.CommitAsync();

        var confirmationToken =
            await userManager.GenerateEmailConfirmationTokenAsync(user);
        var confirmationUrl = Url.Action(
            "ConfirmEmail",
            "Account",
            new { userId = user.Id, token = confirmationToken },
            Request.Scheme);
        var resetToken = await userManager.GeneratePasswordResetTokenAsync(user);
        var resetUrl = Url.Action(
            "ResetPassword",
            "Account",
            new { email = user.Email, token = resetToken },
            Request.Scheme);

        var invitationSent = await emailSender.SendEmailAsync(
            user.Email!,
            "Tài khoản DemoMVC1",
            $"<p>Tài khoản của bạn đã được tạo.</p><p><a href=\"{confirmationUrl}\">Xác thực email</a></p><p><a href=\"{resetUrl}\">Tạo mật khẩu</a></p>");

        if (invitationSent)
        {
            TempData["UserManagementMessage"] =
                $"Đã tạo tài khoản Student và gửi hướng dẫn đến {user.Email}.";
        }
        else
        {
            TempData["UserManagementError"] =
                $"Đã tạo tài khoản Student nhưng email đến {user.Email} chưa gửi được. Hãy kiểm tra cấu hình SMTP rồi gửi lại liên kết đặt mật khẩu.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        return user == null
            ? NotFound()
            : View(new UserEditViewModel
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber
            });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UserEditViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.FindByIdAsync(model.Id);
        if (user == null)
        {
            return NotFound();
        }

        var emailChanged = !string.Equals(
            user.Email,
            model.Email,
            StringComparison.OrdinalIgnoreCase);
        var emailConfirmationSent = true;
        if (emailChanged && user.Id == userManager.GetUserId(User))
        {
            ModelState.AddModelError(
                nameof(model.Email),
                "Không thể đổi email của chính tài khoản đang đăng nhập tại đây.");
            return View(model);
        }

        if (emailChanged)
        {
            var existing = await userManager.FindByEmailAsync(model.Email);
            if (existing != null && existing.Id != user.Id)
            {
                ModelState.AddModelError(nameof(model.Email), "Email này đã được sử dụng.");
                return View(model);
            }

            var token = await userManager.GenerateChangeEmailTokenAsync(user, model.Email.Trim());
            var confirmationUrl = Url.Action(
                "ConfirmEmailChange",
                "Account",
                new { userId = user.Id, email = model.Email.Trim(), token },
                Request.Scheme);
            emailConfirmationSent = await emailSender.SendEmailAsync(
                model.Email.Trim(),
                "Xác nhận thay đổi email DemoMVC1",
                $"<p>Quản trị viên yêu cầu đổi email tài khoản.</p><p><a href=\"{confirmationUrl}\">Xác nhận địa chỉ email mới</a></p>");
        }

        user.PhoneNumber = model.PhoneNumber?.Trim();
        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            AddIdentityErrors(updateResult);
            return View(model);
        }

        if (emailChanged && !emailConfirmationSent)
        {
            TempData["UserManagementError"] =
                "Đã lưu thông tin khác, nhưng email xác nhận chưa gửi được; địa chỉ email vẫn chưa thay đổi.";
        }
        else
        {
            TempData["UserManagementMessage"] = emailChanged
                ? "Đã cập nhật thông tin và gửi yêu cầu xác nhận email mới."
                : "Đã cập nhật thông tin tài khoản.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Lock(string id)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable);
        var user = await userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        if (user.Id == userManager.GetUserId(User))
        {
            return Forbid();
        }

        var roles = await userManager.GetRolesAsync(user);
        if (roles.Contains("Admin") &&
            (!user.LockoutEnabled ||
             user.LockoutEnd == null ||
             user.LockoutEnd <= DateTimeOffset.UtcNow) &&
            !await AdminAccountSafety.HasAnotherActiveAdminAsync(userManager, user.Id))
        {
            TempData["UserManagementError"] =
                "Không thể khóa tài khoản Admin cuối cùng còn hoạt động.";
            return RedirectToAction(nameof(Index));
        }

        var enabled = await userManager.SetLockoutEnabledAsync(user, true);
        var locked = enabled.Succeeded
            ? await userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddYears(100))
            : enabled;
        if (!locked.Succeeded)
        {
            AddIdentityErrors(locked);
            TempData["UserManagementError"] = "Không thể khóa tài khoản.";
        }
        else
        {
            await transaction.CommitAsync();
            TempData["UserManagementMessage"] = "Đã khóa tài khoản.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unlock(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        var result = await userManager.SetLockoutEndDateAsync(user, null);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            TempData["UserManagementError"] = "Không thể mở khóa tài khoản.";
        }
        else
        {
            TempData["UserManagementMessage"] = "Đã mở khóa tài khoản.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendPasswordReset(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        if (string.IsNullOrEmpty(user.Email))
        {
            TempData["UserManagementError"] = "Tài khoản không có email để gửi liên kết.";
            return RedirectToAction(nameof(Index));
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var resetUrl = Url.Action(
            "ResetPassword",
            "Account",
            new { email = user.Email, token },
            Request.Scheme);
        var sent = await emailSender.SendEmailAsync(
            user.Email,
            "Đặt lại mật khẩu DemoMVC1",
            $"<p>Quản trị viên đã yêu cầu đặt lại mật khẩu cho tài khoản của bạn.</p><p><a href=\"{resetUrl}\">Đặt mật khẩu mới</a></p>");

        if (sent)
        {
            TempData["UserManagementMessage"] =
                $"Đã gửi liên kết đặt lại mật khẩu đến {user.Email}.";
        }
        else
        {
            TempData["UserManagementError"] =
                $"Không gửi được liên kết đặt lại mật khẩu đến {user.Email}. Hãy kiểm tra cấu hình SMTP rồi thử lại.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable);
        var user = await userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound();
        }

        if (user.Id == userManager.GetUserId(User))
        {
            return Forbid();
        }

        var roles = await userManager.GetRolesAsync(user);
        if (roles.Contains("Admin") &&
            !await AdminAccountSafety.HasAnotherActiveAdminAsync(userManager, user.Id))
        {
            TempData["UserManagementError"] =
                "Không thể xóa tài khoản Admin cuối cùng còn hoạt động.";
            return RedirectToAction(nameof(Index));
        }

        var hasStudentProfile = await context.Students
            .AnyAsync(student => student.IdentityUserId == user.Id);
        var hasLecturerAssignments = await context.LecturerAssignments
            .AnyAsync(assignment => assignment.LecturerUserId == user.Id);
        if (hasStudentProfile || hasLecturerAssignments)
        {
            TempData["UserManagementError"] =
                "Không thể xóa tài khoản đang liên kết hồ sơ sinh viên hoặc được phân công giảng dạy. Hãy khóa tài khoản nếu cần.";
            return RedirectToAction(nameof(Index));
        }

        var result = await userManager.DeleteAsync(user);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            TempData["UserManagementError"] = "Không thể xóa tài khoản.";
        }
        else
        {
            await transaction.CommitAsync();
            TempData["UserManagementMessage"] = "Đã xóa tài khoản.";
        }

        return RedirectToAction(nameof(Index));
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }

    private static string EscapeLikePattern(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
