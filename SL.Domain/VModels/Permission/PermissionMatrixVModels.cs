namespace SL.Domain.VModels.Permission
{
    public sealed class PermissionEntryRequest
    {
        public string FunctionId { get; set; } = null!;
        public long PermissionMask { get; set; }
    }

    public sealed class UpdateRolePermissionsRequest
    {
        public List<PermissionEntryRequest> Permissions { get; set; } = new();
    }

    public sealed class UpdateUserPermissionsRequest
    {
        public List<PermissionEntryRequest> Permissions { get; set; } = new();
    }

    public sealed class FunctionPermissionItemVModel
    {
        public string FunctionId { get; set; } = null!;
        public string FunctionName { get; set; } = null!;
        public string? ParentId { get; set; }
        public int SortOrder { get; set; }
        public long SupportedMask { get; set; }
        public long PermissionMask { get; set; }
        public IReadOnlyList<long> GrantedActionIds { get; set; } = Array.Empty<long>();
    }

    public sealed class RolePermissionsVModel
    {
        public string RoleId { get; set; } = null!;
        public string RoleName { get; set; } = null!;
        public bool IsActive { get; set; }
        public List<FunctionPermissionItemVModel> Permissions { get; set; } = new();
    }

    public sealed class UserFunctionPermissionItemVModel
    {
        public string FunctionId { get; set; } = null!;
        public string FunctionName { get; set; } = null!;
        public string? ParentId { get; set; }
        public int SortOrder { get; set; }
        public long SupportedMask { get; set; }
        public long RoleMask { get; set; }
        public long DirectMask { get; set; }
        public long EffectiveMask { get; set; }
        public IReadOnlyList<long> EffectiveActionIds { get; set; } = Array.Empty<long>();
    }

    public sealed class UserPermissionsVModel
    {
        public string UserId { get; set; } = null!;
        public string? UserName { get; set; }
        public string? Email { get; set; }
        public string? FullName { get; set; }
        public bool IsActive { get; set; }
        public List<string> Roles { get; set; } = new();
        public string PermissionVersion { get; set; } = string.Empty;
        public List<UserFunctionPermissionItemVModel> Permissions { get; set; } = new();
    }

    public sealed class UserPermissionSnapshot
    {
        public string UserId { get; set; } = null!;
        public bool IsActive { get; set; }
        public bool IsLockedOut { get; set; }
        public string PermissionVersion { get; set; } = string.Empty;
        public List<string> ActiveRoles { get; set; } = new();
        public Dictionary<string, Dictionary<string, long>> RolePermissionMasks { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, long> DirectPermissionMasks { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, long> EffectivePermissionMasks { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public sealed record TokenSecurityValidationResult(bool IsValid, string? ErrorCode = null, string? Message = null)
    {
        public static TokenSecurityValidationResult Valid() => new(true);
        public static TokenSecurityValidationResult Invalid(string errorCode, string message) => new(false, errorCode, message);
    }
}
