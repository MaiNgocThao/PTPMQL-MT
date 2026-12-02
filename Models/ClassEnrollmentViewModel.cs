using System.ComponentModel.DataAnnotations;

namespace DemoMVC1.Models;

public class ClassEnrollmentViewModel
{
    public int OriginalClassId { get; set; }
    public string OriginalStudentCode { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int ClassId { get; set; }

    [Required, StringLength(10)]
    public string StudentCode { get; set; } = string.Empty;
}
