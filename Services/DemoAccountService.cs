using System.Security.Claims;
using DemoMVC1.Data;
using DemoMVC1.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Services;

public sealed record DemoAccountCard(string Key, string Role, string Title, string Description);

public sealed class DemoAccountService(
    ApplicationDbContext context,
    UserManager<IdentityUser> userManager,
    SignInManager<IdentityUser> signInManager,
    IConfiguration configuration,
    IHostEnvironment environment)
{
    public const string DemoClaimType = "DemoMVC1:DemoAccount";

    private const string CourseCode = "DEMO101";
    private const string ClassCode = "DEMO-2026-1";
    private const string StudentCode = "DEMO0001";
    private const string DemoClaimValue = "true";

    private static readonly DemoAccountCard[] Accounts =
    [
        new("admin", "Admin", "Quản trị viên", "Xem dashboard và các màn hình quản trị; mọi thao tác ghi bị khóa."),
        new("academicstaff", "AcademicStaff", "Phòng đào tạo", "Trải nghiệm tra cứu sinh viên, môn học, lớp học phần, điểm và báo cáo."),
        new("lecturer", "Lecturer", "Giảng viên", "Xem điểm của lớp được phân công và thông tin khoa."),
        new("student", "Student", "Sinh viên", "Xem hồ sơ, điểm và lịch thi của chính tài khoản này.")
    ];

    public bool IsFeaturePermitted =>
        environment.IsDevelopment() || configuration.GetValue<bool>("DemoAccounts:Enabled");

    public bool IsAvailable =>
        IsFeaturePermitted &&
        Accounts.All(account => !string.IsNullOrWhiteSpace(configuration[PasswordKey(account.Key)]));

    public IReadOnlyList<DemoAccountCard> GetCards() => Accounts;

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            return;
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var demoUsers = new Dictionary<string, IdentityUser>(StringComparer.Ordinal);
            foreach (var account in Accounts)
            {
                var user = await EnsureAccountAsync(account, cancellationToken);
                demoUsers.Add(account.Key, user);
            }

            await EnsureSampleAcademicDataAsync(demoUsers["lecturer"], demoUsers["student"], cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<SignInResult> SignInAsync(string accountKey)
    {
        if (!IsAvailable)
        {
            return SignInResult.Failed;
        }

        var account = Accounts.FirstOrDefault(item =>
            string.Equals(item.Key, accountKey, StringComparison.Ordinal));
        if (account is null)
        {
            return SignInResult.Failed;
        }

        var user = await userManager.FindByEmailAsync(EmailFor(account.Key));
        if (user is null ||
            !await IsDemoAccountAsync(user) ||
            !await userManager.IsInRoleAsync(user, account.Role))
        {
            return SignInResult.Failed;
        }

        return await signInManager.PasswordSignInAsync(
            user,
            configuration[PasswordKey(account.Key)]!,
            isPersistent: false,
            lockoutOnFailure: false);
    }

    public async Task<bool> IsDemoAccountAsync(IdentityUser user)
    {
        var claims = await userManager.GetClaimsAsync(user);
        return claims.Any(claim =>
            claim.Type == DemoClaimType && claim.Value == DemoClaimValue);
    }

    private async Task<IdentityUser> EnsureAccountAsync(
        DemoAccountCard account,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var email = EmailFor(account.Key);
        var password = configuration[PasswordKey(account.Key)]!;
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new IdentityUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                LockoutEnabled = false
            };
            EnsureSucceeded(await userManager.CreateAsync(user, password), "create demo account");
            EnsureSucceeded(
                await userManager.AddClaimAsync(user, new Claim(DemoClaimType, DemoClaimValue)),
                "mark demo account");
        }
        else
        {
            if (!await IsDemoAccountAsync(user))
            {
                throw new InvalidOperationException(
                    $"The reserved demo email '{email}' belongs to a non-demo account; choose a different demo email before enabling demo accounts.");
            }

            if (!await userManager.CheckPasswordAsync(user, password))
            {
                var resetToken = await userManager.GeneratePasswordResetTokenAsync(user);
                EnsureSucceeded(
                    await userManager.ResetPasswordAsync(user, resetToken, password),
                    $"synchronize the configured password for demo role {account.Role}");
            }
        }

        if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            EnsureSucceeded(await userManager.UpdateAsync(user), "confirm demo account");
        }

        if (user.LockoutEnabled)
        {
            EnsureSucceeded(await userManager.SetLockoutEnabledAsync(user, false), "disable demo account lockout");
        }

        var currentRoles = await userManager.GetRolesAsync(user);
        foreach (var currentRole in currentRoles.Where(role => role != account.Role))
        {
            EnsureSucceeded(
                await userManager.RemoveFromRoleAsync(user, currentRole),
                $"remove unexpected role from demo {account.Role} account");
        }

        if (!currentRoles.Contains(account.Role, StringComparer.Ordinal))
        {
            EnsureSucceeded(
                await userManager.AddToRoleAsync(user, account.Role),
                $"assign role {account.Role} to demo account");
        }

        var claims = await userManager.GetClaimsAsync(user);
        if (!claims.Any(claim => claim.Type == DemoClaimType && claim.Value == DemoClaimValue))
        {
            EnsureSucceeded(
                await userManager.AddClaimAsync(user, new Claim(DemoClaimType, DemoClaimValue)),
                "mark demo account");
        }

        return user;
    }

    private async Task EnsureSampleAcademicDataAsync(
        IdentityUser lecturer,
        IdentityUser studentUser,
        CancellationToken cancellationToken)
    {
        var course = await context.Courses.SingleOrDefaultAsync(
            item => item.CourseCode == CourseCode,
            cancellationToken);
        if (course is null)
        {
            course = new Course
            {
                CourseCode = CourseCode,
                CourseName = "Môn học trải nghiệm",
                Credits = 3
            };
            context.Courses.Add(course);
            await context.SaveChangesAsync(cancellationToken);
        }

        var courseClass = await context.CourseClasses.SingleOrDefaultAsync(
            item => item.ClassCode == ClassCode,
            cancellationToken);
        if (courseClass is null)
        {
            courseClass = new CourseClass
            {
                ClassCode = ClassCode,
                CourseId = course.CourseId,
                AcademicYear = "2026-2027",
                Semester = 1
            };
            context.CourseClasses.Add(courseClass);
            await context.SaveChangesAsync(cancellationToken);
        }
        else if (courseClass.CourseId != course.CourseId)
        {
            throw new InvalidOperationException(
                $"Reserved demo class code '{ClassCode}' is already associated with a different course.");
        }

        var student = await context.Students.SingleOrDefaultAsync(
            item => item.IdentityUserId == studentUser.Id,
            cancellationToken);
        if (student is null)
        {
            student = await context.Students.SingleOrDefaultAsync(
                item => item.StudentCode == StudentCode,
                cancellationToken);
        }

        if (student is null)
        {
            if (await context.Students.AnyAsync(item => item.Email == EmailFor("student"), cancellationToken))
            {
                throw new InvalidOperationException(
                    "The demo student email is already used by another student profile.");
            }

            var facultyId = await context.Faculties
                .Where(faculty => faculty.FacultyId == 1)
                .Select(faculty => (int?)faculty.FacultyId)
                .SingleOrDefaultAsync(cancellationToken);
            student = new Student
            {
                StudentCode = StudentCode,
                FullName = "Sinh viên trải nghiệm",
                Email = EmailFor("student"),
                FacultyId = facultyId,
                EnrollmentYear = 2026,
                IdentityUserId = studentUser.Id
            };
            context.Students.Add(student);
        }
        else
        {
            if (student.StudentCode == StudentCode && student.Email != EmailFor("student"))
            {
                throw new InvalidOperationException(
                    $"Reserved demo student code '{StudentCode}' is already used by a different profile.");
            }

            if (student.IdentityUserId is not null && student.IdentityUserId != studentUser.Id)
            {
                throw new InvalidOperationException(
                    $"Reserved demo student code '{StudentCode}' is linked to a different Identity account.");
            }

            student.IdentityUserId = studentUser.Id;
        }

        if (!await context.ClassEnrollments.AnyAsync(
                item => item.ClassId == courseClass.ClassId && item.StudentCode == student.StudentCode,
                cancellationToken))
        {
            context.ClassEnrollments.Add(new ClassEnrollment
            {
                ClassId = courseClass.ClassId,
                StudentCode = student.StudentCode
            });
        }

        if (!await context.StudentScores.AnyAsync(
                item => item.ClassId == courseClass.ClassId && item.StudentCode == student.StudentCode,
                cancellationToken))
        {
            context.StudentScores.Add(new StudentScore
            {
                StudentCode = student.StudentCode,
                Subject = course.CourseName,
                ClassId = courseClass.ClassId,
                Score = 9
            });
        }

        if (!await context.ExamSchedules.AnyAsync(
                item => item.ClassId == courseClass.ClassId && item.ExamName == "Kỳ thi trải nghiệm",
                cancellationToken))
        {
            context.ExamSchedules.Add(new ExamSchedule
            {
                ClassId = courseClass.ClassId,
                ExamName = "Kỳ thi trải nghiệm",
                StartsAt = new DateTime(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc),
                Room = "Phòng Demo"
            });
        }

        if (!await context.LecturerAssignments.AnyAsync(
                item => item.ClassId == courseClass.ClassId && item.LecturerUserId == lecturer.Id,
                cancellationToken))
        {
            context.LecturerAssignments.Add(new LecturerAssignment
            {
                ClassId = courseClass.ClassId,
                LecturerUserId = lecturer.Id
            });
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static string EmailFor(string key) => $"demo-{key}@demomvc1.local";

    private static string PasswordKey(string key)
    {
        var section = key switch
        {
            "admin" => "Admin",
            "academicstaff" => "AcademicStaff",
            "lecturer" => "Lecturer",
            "student" => "Student",
            _ => throw new ArgumentOutOfRangeException(nameof(key))
        };
        return $"DemoAccounts:{section}Password";
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not {operation}: {string.Join("; ", result.Errors.Select(error => error.Description))}");
        }
    }
}
