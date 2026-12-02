using System.ComponentModel.DataAnnotations;

namespace DemoMVC1.Models
{
    public class PermissionViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập mã Permission")]
        [StringLength(100, MinimumLength = 3)]
        [RegularExpression(
            @"^[a-z][a-z0-9]*(\.[a-z0-9]+)+$",
            ErrorMessage = "Mã phải theo dạng chữ thường, ví dụ students.read")]
        [Display(Name = "Mã Permission")]
        public string Code { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập tên Permission")]
        [StringLength(150)]
        [Display(Name = "Tên Permission")]
        public string Name { get; set; } = string.Empty;

        [StringLength(500)]
        [Display(Name = "Mô tả")]
        public string? Description { get; set; }
    }

    public class RolePermissionViewModel
    {
        public string RoleId { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
        public List<PermissionCheckboxViewModel> Permissions { get; set; } = [];
    }

    public class PermissionCheckboxViewModel
    {
        public int PermissionId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool Selected { get; set; }
    }
}
