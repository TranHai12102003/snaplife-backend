using System.Security.Cryptography;
using System.Text;
using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Engine;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices.Permission;
using SL.Domain.VModels.Permission;

namespace SL.Services.Services.Permission
{
    /// <summary>
    /// Manages User Direct Binary Permissions (AspNetUserClaims ONLY), User Role Assignments,
    /// User Active State, and computes Grant-Only Effective Permissions + deterministic PermissionVersion ("pver").
    /// </summary>
    public sealed class UserPermissionService : IUserPermissionService
    {
        private readonly IIdentityService _identityService;
        private readonly IRolePermissionService _rolePermissionService;
        private readonly IFunctionRepository _functionRepository;
        private readonly IRefreshTokenRepository _refreshTokenRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPermissionMaskEngine _maskEngine;
        private readonly IPermissionCacheService _cacheService;
        private readonly ICurrentUserService _currentUser;

        public UserPermissionService(
            IIdentityService identityService,
            IRolePermissionService rolePermissionService,
            IFunctionRepository functionRepository,
            IRefreshTokenRepository refreshTokenRepository,
            IUnitOfWork unitOfWork,
            IPermissionMaskEngine maskEngine,
            IPermissionCacheService cacheService,
            ICurrentUserService currentUser)
        {
            _identityService = identityService;
            _rolePermissionService = rolePermissionService;
            _functionRepository = functionRepository;
            _refreshTokenRepository = refreshTokenRepository;
            _unitOfWork = unitOfWork;
            _maskEngine = maskEngine;
            _cacheService = cacheService;
            _currentUser = currentUser;
        }

        public async Task<ResponseResult> GetAdminUsersAsync(BaseFilterParams filter, CancellationToken ct = default)
        {
            var data = await _identityService.GetAdminUsersAsync(filter ?? new BaseFilterParams(), ct);
            return new SuccessResponseResult(data);
        }

        public async Task<ResponseResult> GetUserPermissionsAsync(
            string userId,
            bool activeFunctionsOnly = true,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return new ErrorResponseResult("UserId is required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var user = await _identityService.FindByIdAsync(userId);
            if (user == null)
            {
                return new ErrorResponseResult($"User '{userId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
            }

            var snapshot = await BuildUserPermissionSnapshotAsync(userId, ct);
            if (snapshot == null)
            {
                return new ErrorResponseResult($"User '{userId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
            }

            var functions = await _functionRepository.GetAllAsync(activeFunctionsOnly, ct);
            var items = new List<UserFunctionPermissionItemVModel>();

            foreach (var fn in functions)
            {
                long supportedMask = 0;
                foreach (var aif in fn.ActionInFunctions)
                {
                    if (aif.Action == null || aif.Action.IsActive)
                    {
                        supportedMask |= aif.ActionId;
                    }
                }

                var roleMasks = snapshot.RolePermissionMasks.Values
                    .Select(rm => rm.GetValueOrDefault(fn.Id, 0L));
                var combinedRoleMask = _maskEngine.CombineGrantOnly(roleMasks) & supportedMask;
                var directMask = snapshot.DirectPermissionMasks.GetValueOrDefault(fn.Id, 0L) & supportedMask;
                var effectiveMask = (combinedRoleMask | directMask) & supportedMask;

                items.Add(new UserFunctionPermissionItemVModel
                {
                    FunctionId = fn.Id,
                    FunctionName = fn.Name,
                    ParentId = fn.ParentId,
                    SortOrder = fn.SortOrder,
                    SupportedMask = supportedMask,
                    RoleMask = combinedRoleMask,
                    DirectMask = directMask,
                    EffectiveMask = effectiveMask,
                    EffectiveActionIds = _maskEngine.ExtractBits(effectiveMask)
                });
            }

            var response = new UserPermissionsVModel
            {
                UserId = user.Id,
                UserName = user.UserName,
                Email = user.Email,
                FullName = user.FullName,
                IsActive = snapshot.IsActive,
                Roles = snapshot.ActiveRoles,
                PermissionVersion = snapshot.PermissionVersion,
                Permissions = items
            };

            return new SuccessResponseResult(response);
        }

        public async Task<ResponseResult> UpdateUserPermissionsAsync(
            string userId,
            UpdateUserPermissionsRequest request,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(userId) || request == null)
            {
                return new ErrorResponseResult("UserId and Permissions payload are required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var user = await _identityService.FindByIdAsync(userId);
            if (user == null)
            {
                return new ErrorResponseResult($"User '{userId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
            }

            var supportedMaskMap = await _functionRepository.GetSupportedMaskMapAsync(activeOnly: true, ct);
            var validatedTargets = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

            // Fail-fast: validate all requested masks before mutating AspNetUserClaims
            foreach (var item in request.Permissions)
            {
                var functionId = item.FunctionId?.Trim().ToUpperInvariant() ?? string.Empty;
                if (string.IsNullOrEmpty(functionId))
                {
                    return new ErrorResponseResult("FunctionId cannot be empty.", PermissionConstants.ErrorCodes.ValidationError);
                }

                if (validatedTargets.ContainsKey(functionId))
                {
                    return new ErrorResponseResult(
                        $"Duplicate FunctionId '{functionId}' in request.",
                        PermissionConstants.ErrorCodes.ValidationError);
                }

                if (!supportedMaskMap.TryGetValue(functionId, out var supportedMask))
                {
                    return new ErrorResponseResult(
                        $"Function '{functionId}' does not exist or is inactive.",
                        PermissionConstants.ErrorCodes.ValidationError);
                }

                var validation = _maskEngine.ValidateMask(item.PermissionMask, supportedMask);
                if (!validation.IsValid)
                {
                    return new ErrorResponseResult(
                        validation.ErrorMessage ?? $"Invalid PermissionMask for '{functionId}'.",
                        PermissionConstants.ErrorCodes.ValidationError);
                }

                validatedTargets[functionId] = item.PermissionMask;
            }

            var replaceResult = await _identityService.ReplaceUserPermissionClaimsAsync(userId, validatedTargets, ct);
            if (!replaceResult.Succeeded)
            {
                return new ErrorResponseResult(
                    string.Join(", ", replaceResult.Errors),
                    PermissionConstants.ErrorCodes.ValidationError);
            }

            await _identityService.UpdateSecurityStampAsync(userId, ct);
            await _cacheService.InvalidateUserAsync(userId, ct);

            var updated = await GetUserPermissionsAsync(userId, activeFunctionsOnly: true, ct);
            updated.Message = "User direct permissions updated successfully.";
            return updated;
        }

        public async Task<ResponseResult> AssignRolesToUserAsync(
            string userId,
            AssignRolesToUserRequest request,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(userId) || request == null)
            {
                return new ErrorResponseResult("UserId and RoleNames are required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var user = await _identityService.FindByIdAsync(userId);
            if (user == null)
            {
                return new ErrorResponseResult($"User '{userId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
            }

            var allRoles = await _identityService.GetAllRolesAsync(ct);
            var roleByName = allRoles.ToDictionary(r => r.Name, StringComparer.OrdinalIgnoreCase);
            var resolvedNames = new List<string>();

            foreach (var rawName in request.RoleNames.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var trimmed = rawName?.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;

                if (!roleByName.TryGetValue(trimmed, out var roleInfo))
                {
                    return new ErrorResponseResult($"Role '{trimmed}' does not exist.", PermissionConstants.ErrorCodes.ValidationError);
                }

                if (!roleInfo.IsActive)
                {
                    return new ErrorResponseResult($"Role '{roleInfo.Name}' is disabled.", PermissionConstants.ErrorCodes.ValidationError);
                }

                resolvedNames.Add(roleInfo.Name);
            }

            var result = await _identityService.SetUserRolesAsync(userId, resolvedNames, ct);
            if (!result.Succeeded)
            {
                return new ErrorResponseResult(string.Join(", ", result.Errors), PermissionConstants.ErrorCodes.ValidationError);
            }

            await _identityService.UpdateSecurityStampAsync(userId, ct);
            await _cacheService.InvalidateUserAsync(userId, ct);

            var updated = await GetUserPermissionsAsync(userId, activeFunctionsOnly: true, ct);
            updated.Message = "User roles updated successfully.";
            return updated;
        }

        public async Task<ResponseResult> SetUserActiveAsync(
            string userId,
            SetUserActiveRequest request,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(userId) || request == null)
            {
                return new ErrorResponseResult("UserId is required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            if (string.Equals(userId, _currentUser.UserId, StringComparison.Ordinal) && !request.IsActive)
            {
                return new ErrorResponseResult(
                    "You cannot deactivate your own account.",
                    PermissionConstants.ErrorCodes.ValidationError);
            }

            var result = await _identityService.SetUserActiveAsync(userId, request.IsActive, _currentUser.UserId, ct);
            if (!result.Succeeded)
            {
                return new ErrorResponseResult(string.Join(", ", result.Errors), PermissionConstants.ErrorCodes.NotFound);
            }

            if (!request.IsActive)
            {
                await _refreshTokenRepository.RevokeAllActiveByUserAsync(userId, ct);
                await _unitOfWork.SaveChangesAsync();
            }

            await _cacheService.InvalidateUserAsync(userId, ct);
            return new SuccessResponseResult(
                new { UserId = userId, request.IsActive },
                request.IsActive ? "User activated successfully." : "User deactivated and sessions revoked.");
        }

        public async Task<UserPermissionSnapshot?> BuildUserPermissionSnapshotAsync(
            string userId,
            CancellationToken ct = default)
        {
            var securityState = await _identityService.GetUserSecurityStateAsync(userId, ct);
            if (securityState == null)
            {
                return null;
            }

            var supportedMaskMap = await _functionRepository.GetSupportedMaskMapAsync(activeOnly: true, ct);
            var assignedRoleNames = await _identityService.GetRolesAsync(userId);
            var allRoles = await _identityService.GetAllRolesAsync(ct);
            var activeRolesByName = allRoles
                .Where(r => r.IsActive)
                .ToDictionary(r => r.Name, StringComparer.OrdinalIgnoreCase);

            var activeRoles = new List<string>();
            var rolePermissionMasks = new Dictionary<string, Dictionary<string, long>>(StringComparer.OrdinalIgnoreCase);

            foreach (var roleName in assignedRoleNames.OrderBy(r => r, StringComparer.OrdinalIgnoreCase))
            {
                if (!activeRolesByName.TryGetValue(roleName, out var roleInfo))
                {
                    continue; // Skip disabled roles
                }

                activeRoles.Add(roleInfo.Name);
                var rawRoleMap = await _rolePermissionService.GetRolePermissionMaskMapAsync(roleInfo.Id, ct);

                var clampedRoleMap = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                foreach (var (fnId, rawMask) in rawRoleMap)
                {
                    if (supportedMaskMap.TryGetValue(fnId, out var supportedMask))
                    {
                        var clamped = rawMask & supportedMask;
                        if (clamped > 0)
                        {
                            clampedRoleMap[fnId] = clamped;
                        }
                    }
                }

                rolePermissionMasks[roleInfo.Name] = clampedRoleMap;
            }

            // Direct User Claims (AspNetUserClaims)
            var userClaims = await _identityService.GetUserClaimsAsync(userId, ct);
            var directPermissionMasks = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            foreach (var claim in userClaims)
            {
                if (PermissionConstants.TryExtractFunctionId(claim.Type, out var fnId) &&
                    _maskEngine.TryParseMask(claim.Value, out var rawMask) &&
                    supportedMaskMap.TryGetValue(fnId, out var supportedMask))
                {
                    var clamped = rawMask & supportedMask;
                    if (clamped > 0)
                    {
                        directPermissionMasks[fnId] = directPermissionMasks.TryGetValue(fnId, out var existing)
                            ? existing | clamped
                            : clamped;
                    }
                }
            }

            // Grant-Only Effective Permissions = OR(All Active Roles) | Direct
            var effectivePermissionMasks = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            foreach (var fnId in supportedMaskMap.Keys)
            {
                var roleMasks = rolePermissionMasks.Values.Select(m => m.GetValueOrDefault(fnId, 0L));
                var directMask = directPermissionMasks.GetValueOrDefault(fnId, 0L);
                var effective = _maskEngine.CombineGrantOnly(roleMasks, directMask);
                if (effective > 0)
                {
                    effectivePermissionMasks[fnId] = effective;
                }
            }

            var permissionVersion = ComputePermissionVersion(
                securityState.SecurityStamp,
                securityState.IsActive,
                activeRoles,
                rolePermissionMasks,
                directPermissionMasks);

            return new UserPermissionSnapshot
            {
                UserId = userId,
                IsActive = securityState.IsActive,
                IsLockedOut = securityState.IsLockedOut,
                PermissionVersion = permissionVersion,
                ActiveRoles = activeRoles,
                RolePermissionMasks = rolePermissionMasks,
                DirectPermissionMasks = directPermissionMasks,
                EffectivePermissionMasks = effectivePermissionMasks
            };
        }

        private static string ComputePermissionVersion(
            string securityStamp,
            bool isActive,
            List<string> activeRoles,
            Dictionary<string, Dictionary<string, long>> rolePermissionMasks,
            Dictionary<string, long> directPermissionMasks)
        {
            var sb = new StringBuilder();
            sb.Append(securityStamp).Append('|').Append(isActive ? '1' : '0').Append('|');

            foreach (var role in activeRoles.OrderBy(r => r, StringComparer.OrdinalIgnoreCase))
            {
                sb.Append("R:").Append(role).Append('=');
                if (rolePermissionMasks.TryGetValue(role, out var fnMap))
                {
                    foreach (var kv in fnMap.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
                    {
                        sb.Append(kv.Key).Append(':').Append(kv.Value).Append(',');
                    }
                }
                sb.Append(';');
            }

            sb.Append("U:");
            foreach (var kv in directPermissionMasks.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                sb.Append(kv.Key).Append(':').Append(kv.Value).Append(',');
            }

            var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
            return Convert.ToHexString(hashBytes)[..16].ToLowerInvariant();
        }
    }
}
