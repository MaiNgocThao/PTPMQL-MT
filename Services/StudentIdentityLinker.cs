using DemoMVC1.Data;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC1.Services;

public enum StudentIdentityLinkOutcome
{
    EmailNotConfirmed,
    AlreadyLinked,
    NoMatchingStudent,
    AmbiguousStudent,
    StudentLinkedToAnotherAccount,
    Linked
}

public sealed class StudentIdentityLinker(ApplicationDbContext context)
{
    public async Task<StudentIdentityLinkOutcome> LinkConfirmedStudentAsync(
        string userId,
        string? email,
        bool emailConfirmed)
    {
        if (!emailConfirmed || string.IsNullOrWhiteSpace(email))
        {
            return StudentIdentityLinkOutcome.EmailNotConfirmed;
        }

        var existingLink = await context.Students
            .AnyAsync(student => student.IdentityUserId == userId);
        if (existingLink)
        {
            return StudentIdentityLinkOutcome.AlreadyLinked;
        }

        var normalizedEmail = email.Trim().ToUpperInvariant();
        var matches = await context.Students
            .Where(student => student.Email.Trim().ToUpper() == normalizedEmail)
            .Take(2)
            .ToListAsync();

        if (matches.Count == 0)
        {
            return StudentIdentityLinkOutcome.NoMatchingStudent;
        }

        if (matches.Count > 1)
        {
            return StudentIdentityLinkOutcome.AmbiguousStudent;
        }

        var student = matches[0];
        if (student.IdentityUserId != null)
        {
            return StudentIdentityLinkOutcome.StudentLinkedToAnotherAccount;
        }

        student.IdentityUserId = userId;
        await context.SaveChangesAsync();
        return StudentIdentityLinkOutcome.Linked;
    }
}
