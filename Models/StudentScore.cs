using System.ComponentModel.DataAnnotations;
    namespace DemoMVC1.Models
{
    public class StudentScore
    {
        [Key]
        public int Id { get; set; }
        public string StudentCode { get; set; } = default!;
        public Student Student { get; set; } = null!;
        public string Subject { get; set; } = default!;
        public int? ClassId { get; set; }
        public CourseClass? CourseClass { get; set; }

        [Range(0, 10, ErrorMessage = "Điểm phải nằm trong khoảng từ 0 đến 10")]
        public double Score { get; set; }

    }
}