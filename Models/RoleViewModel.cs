using System.ComponentModel.DataAnnotations;

namespace DemoMVC1.Models
{
    public class RoleViewModel
    {
        public string? Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên role")]
        [StringLength(100, MinimumLength = 2,
            ErrorMessage = "Tên role phải từ 2 đến 100 ký tự")]
        [Display(Name = "Tên role")]
        public string Name { get; set; } = string.Empty;
    }

    public class UserRoleViewModel
    {
        public string UserId { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public List<RoleCheckboxViewModel> Roles { get; set; } = [];
    }

    public class RoleCheckboxViewModel
    {
        public string RoleName { get; set; } = string.Empty;
        public bool Selected { get; set; }
    }
}
