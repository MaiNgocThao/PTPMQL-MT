using DemoMVC1.Models;
using DemoMVC1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using DemoMVC1.Security;

namespace DemoMVC1.Controllers
{
    public class AccountController(
        UserManager<IdentityUser> userManager,
        SignInManager<IdentityUser> signInManager,
        IAppEmailSender emailSender,
        StudentIdentityLinker studentIdentityLinker,
        DemoAccountService demoAccounts) : Controller
    {
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register()
        {
            return User.Identity?.IsAuthenticated == true
                ? RedirectToAction("Index", "Home")
                : View(new RegisterViewModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = new IdentityUser
            {
                UserName = model.Email,
                Email = model.Email
            };

            var result = await userManager.CreateAsync(user, model.Password);
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(user, "Student");
                var confirmationToken = await userManager.GenerateEmailConfirmationTokenAsync(user);
                var confirmationLink = Url.Action(
                    nameof(ConfirmEmail),
                    "Account",
                    new { userId = user.Id, token = confirmationToken },
                    Request.Scheme);

                await emailSender.SendEmailAsync(
                    user.Email!,
                    "Xác thực tài khoản DemoMVC1",
                    $"<p>Chào bạn,</p><p>Vui lòng <a href=\"{confirmationLink}\">xác thực tài khoản</a> để đăng nhập.</p>");

                ViewBag.ConfirmationSent = true;
                return View("RegisterConfirmation");
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            SetLoginViewData(returnUrl);
            return View(new LoginViewModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            if (!ModelState.IsValid)
            {
                SetLoginViewData(returnUrl);
                return View(model);
            }

            var existingUser = await userManager.FindByEmailAsync(model.Email);
            if (existingUser is not null &&
                await demoAccounts.IsDemoAccountAsync(existingUser) &&
                !demoAccounts.IsAvailable)
            {
                ModelState.AddModelError(string.Empty, "Tài khoản trải nghiệm hiện không được bật.");
                SetLoginViewData(returnUrl);
                return View(model);
            }

            var result = await signInManager.PasswordSignInAsync(
                model.Email,
                model.Password,
                model.RememberMe,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                if (existingUser is null || !await demoAccounts.IsDemoAccountAsync(existingUser))
                {
                    await emailSender.SendEmailAsync(
                        model.Email,
                        "Thông báo bảo mật: đăng nhập thành công",
                        $"<p>Tài khoản {model.Email} vừa đăng nhập vào DemoMVC1 lúc {DateTime.Now:dd/MM/yyyy HH:mm:ss}.</p>");
                }

                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                {
                    return Redirect(returnUrl);
                }

                return RedirectToAction("Index", "Dashboard");
            }

            if (result.IsLockedOut)
            {
                ModelState.AddModelError(string.Empty,
                    "Tài khoản đã tạm khóa do đăng nhập sai nhiều lần.");
            }
            else
            {
                ModelState.AddModelError(string.Empty,
                    "Email hoặc mật khẩu không đúng.");
            }

            SetLoginViewData(returnUrl);
            return View(model);
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DemoLogin(string? role)
        {
            if (!demoAccounts.IsAvailable)
            {
                return NotFound();
            }

            var result = await demoAccounts.SignInAsync(role ?? string.Empty);
            if (result.Succeeded)
            {
                return RedirectToAction("Index", "Dashboard");
            }

            TempData["DemoLoginError"] = "Không thể đăng nhập tài khoản trải nghiệm. Kiểm tra cấu hình Demo và thử lại.";
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> ConfirmEmail(string? userId, string? token)
        {
            if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(token))
            {
                return BadRequest();
            }

            var user = await userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound();
            }

            var result = await userManager.ConfirmEmailAsync(user, token);
            ViewBag.Confirmed = result.Succeeded;
            if (result.Succeeded)
            {
                ViewBag.StudentLinkOutcome =
                    await studentIdentityLinker.LinkConfirmedStudentAsync(
                        user.Id,
                        user.Email,
                        user.EmailConfirmed);
            }
            return View();
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ForgotPassword()
        {
            return View(new ForgotPasswordViewModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await userManager.FindByEmailAsync(model.Email);
            if (user != null)
            {
                var token = await userManager.GeneratePasswordResetTokenAsync(user);
                var resetLink = Url.Action(
                    nameof(ResetPassword),
                    "Account",
                    new { email = model.Email, token },
                    Request.Scheme);

                await emailSender.SendEmailAsync(
                    model.Email,
                    "Yêu cầu đặt lại mật khẩu DemoMVC1",
                    $"<p>Chúng tôi nhận được yêu cầu đặt lại mật khẩu.</p><p><a href=\"{resetLink}\">Đặt lại mật khẩu</a></p><p>Nếu bạn không yêu cầu, hãy bỏ qua email này.</p>");
            }

            return View("ForgotPasswordConfirmation");
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetPassword(string? email, string? token)
        {
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(token))
            {
                return BadRequest();
            }

            return View(new ResetPasswordViewModel
            {
                Email = email,
                Token = token
            });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                return View("ResetPasswordConfirmation");
            }

            var result = await userManager.ResetPasswordAsync(
                user,
                model.Token,
                model.Password);

            if (result.Succeeded)
            {
                await emailSender.SendEmailAsync(
                    user.Email!,
                    "Thông báo bảo mật: mật khẩu đã thay đổi",
                    $"<p>Mật khẩu tài khoản {user.Email} vừa được thay đổi thành công lúc {DateTime.Now:dd/MM/yyyy HH:mm:ss}.</p>");

                return View("ResetPasswordConfirmation");
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> ChangeEmail()
        {
            var user = await userManager.GetUserAsync(User);
            if (user == null)
            {
                return Challenge();
            }

            ViewBag.CurrentEmail = user.Email;
            return View(new ChangeEmailViewModel());
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeEmail(ChangeEmailViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await userManager.GetUserAsync(User);
            if (user == null)
            {
                return Challenge();
            }

            var token = await userManager.GenerateChangeEmailTokenAsync(
                user,
                model.NewEmail);
            var confirmLink = Url.Action(
                nameof(ConfirmEmailChange),
                "Account",
                new { userId = user.Id, email = model.NewEmail, token },
                Request.Scheme);

            await emailSender.SendEmailAsync(
                model.NewEmail,
                "Xác nhận thay đổi email DemoMVC1",
                $"<p>Nhấn <a href=\"{confirmLink}\">xác nhận email mới</a> để hoàn tất thay đổi.</p>");

            ViewBag.EmailSent = true;
            ViewBag.NewEmail = model.NewEmail;
            return View("ChangeEmailConfirmation");
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> ConfirmEmailChange(
            string? userId,
            string? email,
            string? token)
        {
            if (string.IsNullOrEmpty(userId) ||
                string.IsNullOrEmpty(email) ||
                string.IsNullOrEmpty(token))
            {
                return BadRequest();
            }

            var user = await userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound();
            }

            var oldEmail = user.Email;
            var result = await userManager.ChangeEmailAsync(user, email, token);
            if (result.Succeeded)
            {
                await userManager.SetUserNameAsync(user, email);
                await signInManager.RefreshSignInAsync(user);

                if (!string.IsNullOrEmpty(oldEmail))
                {
                    await emailSender.SendEmailAsync(
                        oldEmail,
                        "Thông báo bảo mật: email tài khoản đã thay đổi",
                        $"<p>Email tài khoản DemoMVC1 đã thay đổi từ {oldEmail} sang {email} lúc {DateTime.Now:dd/MM/yyyy HH:mm:ss}.</p>");
                }
            }

            ViewBag.Changed = result.Succeeded;
            ViewBag.NewEmail = email;
            return View();
        }

        [HttpGet]
        [Authorize(Roles = "Admin", Policy = PermissionCodes.Prefix + PermissionCodes.UsersManage)]
        public IActionResult Invite()
        {
            return View(new InviteUserViewModel());
        }

        [HttpPost]
        [Authorize(Roles = "Admin", Policy = PermissionCodes.Prefix + PermissionCodes.UsersManage)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Invite(InviteUserViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                var temporaryPassword =
                    Guid.NewGuid().ToString("N") +
                    "!Aa1";
                user = new IdentityUser
                {
                    UserName = model.Email,
                    Email = model.Email,
                    EmailConfirmed = false
                };
                var createResult = await userManager.CreateAsync(
                    user,
                    temporaryPassword);
                if (!createResult.Succeeded)
                {
                    foreach (var error in createResult.Errors)
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }
                    return View(model);
                }

                await userManager.AddToRoleAsync(user, "Student");
            }

            var confirmationToken =
                await userManager.GenerateEmailConfirmationTokenAsync(user);
            var confirmationLink = Url.Action(
                nameof(ConfirmEmail),
                "Account",
                new { userId = user.Id, token = confirmationToken },
                Request.Scheme);

            var passwordToken =
                await userManager.GeneratePasswordResetTokenAsync(user);
            var passwordLink = Url.Action(
                nameof(ResetPassword),
                "Account",
                new { email = model.Email, token = passwordToken },
                Request.Scheme);

            await emailSender.SendEmailAsync(
                model.Email,
                "Lời mời tham gia DemoMVC1",
                $"<p>Quản trị viên đã mời bạn tham gia DemoMVC1.</p><p><a href=\"{confirmationLink}\">Xác thực tài khoản</a></p><p><a href=\"{passwordLink}\">Tạo mật khẩu tài khoản</a></p>");

            ViewBag.InvitedEmail = model.Email;
            return View("InviteConfirmation");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }

        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }

        private void SetLoginViewData(string? returnUrl)
        {
            ViewData["ReturnUrl"] = returnUrl;
            ViewData["DemoAccountCards"] = demoAccounts.GetCards();
            ViewData["DemoAccountsAvailable"] = demoAccounts.IsAvailable;
            ViewData["DemoAccountsVisible"] = demoAccounts.IsFeaturePermitted;
        }
    }
}
