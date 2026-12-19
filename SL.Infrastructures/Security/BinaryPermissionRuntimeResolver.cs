using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using SL.Domain.Common.Constants;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices.Permission;
using SL.Domain.Security;
using SL.Domain.VModels.Permission;

namespace SL.Infrastructures.Security
{
    /// <summary>
    /// Real-time security state validator &amp; cache-backed permission resolver.
    /// Uses Cache-Aside on IPermissionCacheService so normal requests perform zero DB queries while
    /// Role/User/Permission mutations, Account Deactivation, or Logout revoke stale JWTs immediately.
    /// </summary>
    public sealed class BinaryPermissionRuntimeResolver : IBinaryPermissionRuntimeResolver
    {
        private readonly IUserPermissionService _userPermissionService;
        private readonly IPermissionCacheService _cacheService;

        public BinaryPermissionRuntimeResolver(
            IUserPermissionService userPermissionService,
            IPermissionCacheService cacheService)
        {
            _userPermissionService = userPermissionService;
            _cacheService = cacheService;
        }

        public async Task<TokenSecurityValidationResult> ValidateTokenSecurityStateAsync(
            ClaimsPrincipal principal,
            CancellationToken ct = default)
        {
            // 1. Check jti revocation blacklist (immediate logout / forced revocation)
            var jti = principal.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
            if (!string.IsNullOrWhiteSpace(jti) && await _cacheService.IsTokenRevokedAsync(jti, ct))
            {
                return TokenSecurityValidationResult.Invalid(
                    PermissionConstants.ErrorCodes.TokenRevoked,
                    "Access token has been revoked.");
            }

            // 2. Extract UserId and PermissionVersion ("pver") from JWT
            var userId = principal.FindFirst(PermissionConstants.JwtClaimTypes.UserId)?.Value
                ?? principal.FindFirst(Strings.JwtClaims.Id)?.Value
                ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
            {
                return TokenSecurityValidationResult.Invalid(
                    PermissionConstants.ErrorCodes.Unauthenticated,
                    "Access token is missing user identity claim.");
            }

            var tokenPver = principal.FindFirst(PermissionConstants.JwtClaimTypes.PermissionVersion)?.Value;
            if (string.IsNullOrWhiteSpace(tokenPver))
            {
                return TokenSecurityValidationResult.Invalid(
                    PermissionConstants.ErrorCodes.PermissionVersionMismatch,
                    "Access token is missing PermissionVersion claim. Please refresh your access token.");
            }

            // 3. Load authoritative user security snapshot (Cache-Aside)
            var snapshot = await GetOrLoadUserSnapshotAsync(userId, ct);
            if (snapshot is null || !snapshot.IsActive || snapshot.IsLockedOut)
            {
                return TokenSecurityValidationResult.Invalid(
                    PermissionConstants.ErrorCodes.UserInactive,
                    "User account does not exist or has been disabled.");
            }

            // 4. Compare JWT PermissionVersion with current authoritative version
            if (!string.Equals(snapshot.PermissionVersion, tokenPver, StringComparison.Ordinal))
            {
                return TokenSecurityValidationResult.Invalid(
                    PermissionConstants.ErrorCodes.PermissionVersionMismatch,
                    "User permissions or roles have changed. Please refresh your access token.");
            }

            return TokenSecurityValidationResult.Valid();
        }

        public async Task<BinaryPermissionClaimPayload?> ResolveCacheBackedPermissionsAsync(
            string userId,
            CancellationToken ct = default)
        {
            var snapshot = await GetOrLoadUserSnapshotAsync(userId, ct);
            if (snapshot is null || !snapshot.IsActive || snapshot.IsLockedOut)
            {
                return null;
            }

            return new BinaryPermissionClaimPayload
            {
                Roles = snapshot.RolePermissionMasks,
                Direct = snapshot.DirectPermissionMasks,
                Mode = BinaryPermissionClaimPayload.InlineMode
            };
        }

        private async Task<UserPermissionSnapshot?> GetOrLoadUserSnapshotAsync(string userId, CancellationToken ct)
        {
            var cached = await _cacheService.GetUserSnapshotAsync(userId, ct);
            if (cached is not null)
            {
                return cached;
            }

            var snapshot = await _userPermissionService.BuildUserPermissionSnapshotAsync(userId, ct);
            if (snapshot is null)
            {
                return null;
            }

            await _cacheService.SetUserSnapshotAsync(userId, snapshot, ct: ct);
            return snapshot;
        }
    }
}
