using System.ComponentModel.DataAnnotations;

namespace DemoMVC1.Models
{
    public class InviteUserViewModel
    {
        [Required(ErrorMessage = "Vui lòng nhập email")]
        [EmailAddress(ErrorMessage = "Email không đúng định dạng")]
        [Display(Name = "Email người dùng")]
        public string Email { get; set; } = string.Empty;
    }
}
