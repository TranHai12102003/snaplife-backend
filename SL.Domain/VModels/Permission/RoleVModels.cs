namespace SL.Domain.VModels.Permission
{
    public sealed class RoleVModel
    {
        public string Id { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public bool IsActive { get; set; }
        public int UserCount { get; set; }
    }

    public sealed class RoleCreateRequest
    {
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public sealed class RoleUpdateRequest
    {
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public sealed class AssignRolesToUserRequest
    {
        public List<string> RoleNames { get; set; } = new();
    }

    public sealed class SetUserActiveRequest
    {
        public bool IsActive { get; set; }
    }

    public sealed class AdminUserSummaryVModel
    {
        public string Id { get; set; } = null!;
        public string? UserName { get; set; }
        public string? Email { get; set; }
        public string? FullName { get; set; }
        public string? AvatarUrl { get; set; }
        public bool IsActive { get; set; }
        public List<string> Roles { get; set; } = new();
        public int DirectPermissionCount { get; set; }
        public DateTime? CreatedDate { get; set; }
    }
}
