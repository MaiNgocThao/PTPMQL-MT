using System.ComponentModel.DataAnnotations;

namespace DemoMVC1.Models;

public class Course
{
    [Key]
    public int CourseId { get; set; }

    [Required, StringLength(20)]
    public string CourseCode { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string CourseName { get; set; } = string.Empty;

    [Range(1, 12)]
    public int Credits { get; set; }

    public ICollection<CourseClass> Classes { get; set; } = new List<CourseClass>();
}
