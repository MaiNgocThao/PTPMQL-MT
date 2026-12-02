using System.ComponentModel.DataAnnotations;

namespace DemoMVC1.Models;

public class LecturerAssignmentViewModel
{
    [Range(1, int.MaxValue)]
    public int ClassId { get; set; }

    [Required]
    public string LecturerUserId { get; set; } = string.Empty;
}
