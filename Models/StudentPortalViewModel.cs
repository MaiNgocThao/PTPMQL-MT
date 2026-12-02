namespace DemoMVC1.Models;

public class StudentPortalViewModel
{
    public Student? Student { get; set; }
    public IReadOnlyList<StudentScore> Scores { get; set; } = [];
    public IReadOnlyList<ExamSchedule> Exams { get; set; } = [];
    public string? LinkMessage { get; set; }
}
