using System.ComponentModel.DataAnnotations;

namespace DemoMVC1.Models;

public class ExamSchedule
{
    [Key]
    public int ExamScheduleId { get; set; }

    [Required]
    public int ClassId { get; set; }

    [Required, StringLength(80)]
    public string ExamName { get; set; } = string.Empty;

    [Required]
    public DateTime StartsAt { get; set; }

    [Required, StringLength(100)]
    public string Room { get; set; } = string.Empty;

    public CourseClass CourseClass { get; set; } = null!;
}
