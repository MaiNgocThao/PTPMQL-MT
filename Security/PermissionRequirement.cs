using Microsoft.AspNetCore.Authorization;

namespace DemoMVC1.Security
{
    public sealed class PermissionRequirement(string permissionCode)
        : IAuthorizationRequirement
    {
        public string PermissionCode { get; } = permissionCode;
    }
}
