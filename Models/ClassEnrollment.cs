using System.ComponentModel.DataAnnotations;

namespace DemoMVC1.Models;

public class ClassEnrollment
{
    [Required]
    public int ClassId { get; set; }

    [Required, StringLength(10)]
    public string StudentCode { get; set; } = string.Empty;

    public DateTime EnrolledAt { get; set; } = DateTime.UtcNow;

    public CourseClass CourseClass { get; set; } = null!;
    public Student Student { get; set; } = null!;
}
