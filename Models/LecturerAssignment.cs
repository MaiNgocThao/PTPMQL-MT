using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace DemoMVC1.Models;

public class LecturerAssignment
{
    [Required]
    public int ClassId { get; set; }

    [Required]
    public string LecturerUserId { get; set; } = string.Empty;

    public CourseClass CourseClass { get; set; } = null!;
    public IdentityUser Lecturer { get; set; } = null!;
}
