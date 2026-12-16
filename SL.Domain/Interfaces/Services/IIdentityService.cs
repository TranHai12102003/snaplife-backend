using SL.Domain.Entities;

namespace SL.Domain.Interfaces.Services
{
    public record IdentityOperationResult(bool Succeeded, IReadOnlyList<string> Errors)
    {
        public static IdentityOperationResult Success() => new(true, Array.Empty<string>());
        public static IdentityOperationResult Failure(params string[] errors) => new(false, errors);
    }

    public interface IIdentityService
    {
        Task<AppUser?> FindByIdAsync(string userId);
        Task<AppUser?> FindByEmailAsync(string email);
        Task<AppUser?> FindByUserNameAsync(string userName);
        Task<Dictionary<string, AppUser>> FindByIdsAsync(IEnumerable<string> userIds);
        Task<bool> CheckPasswordAsync(string userId, string password);
        Task<IList<string>> GetRolesAsync(string userId);
        Task<(IdentityOperationResult Result, AppUser? User)> CreateUserAsync(AppUser newUser, string password);
        Task EnsureRoleAndAssignAsync(string userId, string roleName, string? roleDescription = null);
        Task<IdentityOperationResult> UpdateProfileAsync(AppUser user);
        Task<IdentityOperationResult> UpdateAvatarAsync(string userId, string avatarPath, string updatedBy);
        Task<IdentityOperationResult> UpdateCoverImageAsync(string userId, string coverPath, string updatedBy);
        Task IncrementPostsCountAsync(string userId, int delta);
        Task UpdateFollowCountersAsync(string sourceUserId, string targetUserId, int delta);
    }
}
