using Microsoft.Extensions.Caching.Memory;
using SL.Domain.Interfaces.Services;
using SL.Domain.VModels.Permission;

namespace SL.Infrastructures.Security
{
    /// <summary>
    /// High-performance IMemoryCache implementation using an atomic Role/Config Epoch counter:
    /// - Single-user invalidation is O(1) without touching other users.
    /// - Role or Function/Action invalidation bumps the global epoch in O(1), instantly invalidating
    ///   every cached UserPermissionSnapshot without scanning AspNetUserRoles.
    /// - Revoked jti tokens are stored until their JWT expiration.
    /// </summary>
    public sealed class MemoryPermissionCacheService : IPermissionCacheService
    {
        private static readonly TimeSpan DefaultSnapshotTtl = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan DefaultRevocationTtl = TimeSpan.FromMinutes(30);

        private readonly IMemoryCache _memoryCache;
        private long _permissionEpoch;

        public MemoryPermissionCacheService(IMemoryCache memoryCache)
        {
            _memoryCache = memoryCache ?? throw new ArgumentNullException(nameof(memoryCache));
        }

        public Task<UserPermissionSnapshot?> GetUserSnapshotAsync(string userId, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Task.FromResult<UserPermissionSnapshot?>(null);
            }

            _memoryCache.TryGetValue(BuildUserSnapshotKey(userId), out UserPermissionSnapshot? snapshot);
            return Task.FromResult(snapshot);
        }

        public Task SetUserSnapshotAsync(
            string userId,
            UserPermissionSnapshot snapshot,
            TimeSpan? ttl = null,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(userId) || snapshot is null)
            {
                return Task.CompletedTask;
            }

            _memoryCache.Set(BuildUserSnapshotKey(userId), snapshot, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = ttl ?? DefaultSnapshotTtl
            });

            return Task.CompletedTask;
        }

        public Task InvalidateUserAsync(string userId, CancellationToken ct = default)
        {
            if (!string.IsNullOrWhiteSpace(userId))
            {
                _memoryCache.Remove(BuildUserSnapshotKey(userId));
            }

            return Task.CompletedTask;
        }

        public Task InvalidateRoleAsync(string roleId, CancellationToken ct = default)
        {
            Interlocked.Increment(ref _permissionEpoch);
            return Task.CompletedTask;
        }

        public Task InvalidateAllPermissionsAsync(CancellationToken ct = default)
        {
            Interlocked.Increment(ref _permissionEpoch);
            return Task.CompletedTask;
        }

        public Task RevokeTokenAsync(string jti, TimeSpan? remainingLifetime = null, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(jti))
            {
                return Task.CompletedTask;
            }

            var effectiveTtl = remainingLifetime.HasValue && remainingLifetime.Value > TimeSpan.Zero
                ? remainingLifetime.Value
                : DefaultRevocationTtl;

            _memoryCache.Set(BuildRevokedJtiKey(jti), true, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = effectiveTtl
            });

            return Task.CompletedTask;
        }

        public Task<bool> IsTokenRevokedAsync(string jti, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(jti))
            {
                return Task.FromResult(false);
            }

            var isRevoked = _memoryCache.TryGetValue(BuildRevokedJtiKey(jti), out bool revoked) && revoked;
            return Task.FromResult(isRevoked);
        }

        private string BuildUserSnapshotKey(string userId)
        {
            var epoch = Volatile.Read(ref _permissionEpoch);
            return $"sl:bp:snap:{epoch}:{userId}";
        }

        private static string BuildRevokedJtiKey(string jti) => $"sl:bp:revoked:jti:{jti}";
    }
}
