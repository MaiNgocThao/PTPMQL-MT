namespace DemoMVC1.Models;

public class AcademicReportViewModel
{
    public int CourseCount { get; set; }
    public int ClassCount { get; set; }
    public int EnrollmentCount { get; set; }
    public int ScoreCount { get; set; }
    public IReadOnlyList<ClassReportItemViewModel> Classes { get; set; } = [];
}

public class ClassReportItemViewModel
{
    public string ClassCode { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public string AcademicYear { get; set; } = string.Empty;
    public int Semester { get; set; }
    public int EnrollmentCount { get; set; }
    public int ScoreCount { get; set; }
    public double? AverageScore { get; set; }
}
