namespace SL.Domain.Entities
{
    /// <summary>
    /// Read-only projection mapped to SQL View dbo.Permissions (FunctionId, ActionId, RoleId).
    /// Derived dynamically from AspNetRoleClaims + AspNetRoles + ActionInFunctions + Actions via Bitwise AND.
    /// </summary>
    public class PermissionReadModel
    {
        public string FunctionId { get; set; } = null!;
        public long ActionId { get; set; }
        public string RoleId { get; set; } = null!;
    }
}
