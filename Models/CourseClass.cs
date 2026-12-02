using System.ComponentModel.DataAnnotations;

namespace DemoMVC1.Models;

public class CourseClass
{
    [Key]
    public int ClassId { get; set; }

    [Required, StringLength(30)]
    public string ClassCode { get; set; } = string.Empty;

    [Required]
    public int CourseId { get; set; }

    [Required, StringLength(9), RegularExpression(@"^\d{4}-\d{4}$")]
    public string AcademicYear { get; set; } = string.Empty;

    [Range(1, 3)]
    public int Semester { get; set; }

    public Course Course { get; set; } = null!;
    public ICollection<ClassEnrollment> Enrollments { get; set; } = new List<ClassEnrollment>();
    public ICollection<LecturerAssignment> LecturerAssignments { get; set; } = new List<LecturerAssignment>();
    public ICollection<ExamSchedule> ExamSchedules { get; set; } = new List<ExamSchedule>();
}
