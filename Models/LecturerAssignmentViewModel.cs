using System.ComponentModel.DataAnnotations;

namespace DemoMVC1.Models;

public class LecturerAssignmentViewModel
{
    public int OriginalClassId { get; set; }
    public string OriginalLecturerUserId { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int ClassId { get; set; }

    [Required]
    public string LecturerUserId { get; set; } = string.Empty;
}
