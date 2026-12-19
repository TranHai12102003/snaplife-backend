using SL.Domain.VModels.Permission;

namespace SL.Domain.Interfaces.Services
{
    public interface IPermissionCacheService
    {
        Task<UserPermissionSnapshot?> GetUserSnapshotAsync(string userId, CancellationToken ct = default);
        Task SetUserSnapshotAsync(string userId, UserPermissionSnapshot snapshot, TimeSpan? ttl = null, CancellationToken ct = default);
        Task InvalidateUserAsync(string userId, CancellationToken ct = default);
        Task InvalidateRoleAsync(string roleId, CancellationToken ct = default);
        Task InvalidateAllPermissionsAsync(CancellationToken ct = default);
        Task RevokeTokenAsync(string jti, TimeSpan? remainingLifetime = null, CancellationToken ct = default);
        Task<bool> IsTokenRevokedAsync(string jti, CancellationToken ct = default);
    }
}
