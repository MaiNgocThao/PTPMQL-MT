using System.ComponentModel.DataAnnotations;

namespace DemoMVC1.Models;

public class UserListViewModel
{
    public IReadOnlyList<UserListItemViewModel> Users { get; set; } = [];
    public string? SearchTerm { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public int TotalCount { get; set; }
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public class UserListItemViewModel
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Roles { get; set; } = string.Empty;
    public bool IsLocked { get; set; }
}

public class UserDetailsViewModel : UserListItemViewModel
{
    public string? PhoneNumber { get; set; }
    public string? StudentCode { get; set; }
    public DateTimeOffset? LockoutEnd { get; set; }
    public bool EmailConfirmed { get; set; }
}

public class UserEditViewModel
{
    public string Id { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Phone, StringLength(32)]
    public string? PhoneNumber { get; set; }
}
