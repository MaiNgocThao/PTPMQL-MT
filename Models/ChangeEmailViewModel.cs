using System.ComponentModel.DataAnnotations;

namespace DemoMVC1.Models
{
    public class ChangeEmailViewModel
    {
        [Required(ErrorMessage = "Vui lòng nhập email mới")]
        [EmailAddress(ErrorMessage = "Email không đúng định dạng")]
        [Display(Name = "Email mới")]
        public string NewEmail { get; set; } = string.Empty;
    }
}
