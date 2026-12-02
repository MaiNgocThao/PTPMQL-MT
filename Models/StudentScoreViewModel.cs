using System.ComponentModel.DataAnnotations;

namespace DemoMVC1.Models;

public class StudentScoreViewModel
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn lớp học phần.")]
    public int? ClassId { get; set; }

    [Required]
    public string StudentCode { get; set; } = string.Empty;

    [Range(0, 10, ErrorMessage = "Điểm phải nằm trong khoảng 0 đến 10.")]
    public double Score { get; set; }
}
