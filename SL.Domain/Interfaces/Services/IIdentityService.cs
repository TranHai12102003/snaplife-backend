using SL.Domain.Common.Models;
using SL.Domain.Entities;
using SL.Domain.VModels.Permission;

namespace SL.Domain.Interfaces.Services
{
    public record IdentityOperationResult(bool Succeeded, IReadOnlyList<string> Errors)
    {
        public static IdentityOperationResult Success() => new(true, Array.Empty<string>());
        public static IdentityOperationResult Failure(params string[] errors) => new(false, errors);
    }

    public sealed record AppRoleInfo(string Id, string Name, string? Description, bool IsActive, int UserCount = 0);

    public sealed record IdentityClaimItem(string Type, string Value);

    public sealed record UserSecurityStateInfo(string UserId, bool IsActive, bool IsLockedOut, string SecurityStamp);

    public interface IIdentityService
    {
        Task<AppUser?> FindByIdAsync(string userId);
        Task<AppUser?> FindByEmailAsync(string email);
        Task<AppUser?> FindByUserNameAsync(string userName);
        Task<Dictionary<string, AppUser>> FindByIdsAsync(IEnumerable<string> userIds);
        Task<bool> CheckPasswordAsync(string userId, string password);
        Task<IdentityOperationResult> ChangePasswordAsync(string userId, string currentPassword, string newPassword);
        Task<IList<string>> GetRolesAsync(string userId);
        Task<(IdentityOperationResult Result, AppUser? User)> CreateUserAsync(AppUser newUser, string password);
        Task EnsureRoleAndAssignAsync(string userId, string roleName, string? roleDescription = null);
        Task<IdentityOperationResult> UpdateProfileAsync(AppUser user);
        Task<IdentityOperationResult> UpdateAvatarAsync(string userId, string avatarPath, string updatedBy);
        Task<IdentityOperationResult> UpdateCoverImageAsync(string userId, string coverPath, string updatedBy);
        Task IncrementPostsCountAsync(string userId, int delta);
        Task UpdateFollowCountersAsync(string sourceUserId, string targetUserId, int delta);

        // Role & Binary Permission Identity Operations (Phase BP-2)
        Task<List<AppRoleInfo>> GetAllRolesAsync(CancellationToken ct = default);
        Task<AppRoleInfo?> FindRoleByIdAsync(string roleId, CancellationToken ct = default);
        Task<AppRoleInfo?> FindRoleByNameAsync(string roleName, CancellationToken ct = default);
        Task<(IdentityOperationResult Result, AppRoleInfo? Role)> CreateRoleAsync(string name, string? description, bool isActive, string? createdBy, CancellationToken ct = default);
        Task<(IdentityOperationResult Result, AppRoleInfo? Role)> UpdateRoleAsync(string roleId, string name, string? description, bool isActive, string? updatedBy, CancellationToken ct = default);
        Task<IdentityOperationResult> DeleteRoleAsync(string roleId, CancellationToken ct = default);

        Task<IReadOnlyList<IdentityClaimItem>> GetRoleClaimsAsync(string roleId, CancellationToken ct = default);
        Task<IdentityOperationResult> ReplaceRolePermissionClaimsAsync(string roleId, Dictionary<string, long> functionMasks, CancellationToken ct = default);

        Task<IReadOnlyList<IdentityClaimItem>> GetUserClaimsAsync(string userId, CancellationToken ct = default);
        Task<IdentityOperationResult> ReplaceUserPermissionClaimsAsync(string userId, Dictionary<string, long> functionMasks, CancellationToken ct = default);

        Task<IdentityOperationResult> SetUserRolesAsync(string userId, IEnumerable<string> roleNames, CancellationToken ct = default);
        Task<UserSecurityStateInfo?> GetUserSecurityStateAsync(string userId, CancellationToken ct = default);
        Task UpdateSecurityStampAsync(string userId, CancellationToken ct = default);
        Task<IdentityOperationResult> SetUserActiveAsync(string userId, bool isActive, string? updatedBy, CancellationToken ct = default);
        Task<PaginationModel<AdminUserSummaryVModel>> GetAdminUsersAsync(BaseFilterParams filter, CancellationToken ct = default);
    }
}
