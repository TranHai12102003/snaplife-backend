using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Engine;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices.Permission;
using SL.Domain.VModels.Permission;

namespace SL.Services.Services.Permission
{
    public sealed class RolePermissionService : IRolePermissionService
    {
        private readonly IIdentityService _identityService;
        private readonly IFunctionRepository _functionRepository;
        private readonly IPermissionMaskEngine _maskEngine;
        private readonly IPermissionCacheService _cacheService;

        public RolePermissionService(
            IIdentityService identityService,
            IFunctionRepository functionRepository,
            IPermissionMaskEngine maskEngine,
            IPermissionCacheService cacheService)
        {
            _identityService = identityService;
            _functionRepository = functionRepository;
            _maskEngine = maskEngine;
            _cacheService = cacheService;
        }

        public async Task<ResponseResult> GetRolePermissionsAsync(
            string roleId,
            bool activeFunctionsOnly = true,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(roleId))
            {
                return new ErrorResponseResult("RoleId is required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var role = await _identityService.FindRoleByIdAsync(roleId, ct);
            if (role == null)
            {
                return new ErrorResponseResult($"Role '{roleId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
            }

            var data = await BuildRolePermissionsVModelAsync(role, activeFunctionsOnly, ct);
            return new SuccessResponseResult(data);
        }

        public async Task<ResponseResult> UpdateRolePermissionsAsync(
            string roleId,
            UpdateRolePermissionsRequest request,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(roleId) || request == null)
            {
                return new ErrorResponseResult("RoleId and Permissions payload are required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var role = await _identityService.FindRoleByIdAsync(roleId, ct);
            if (role == null)
            {
                return new ErrorResponseResult($"Role '{roleId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
            }

            var supportedMaskMap = await _functionRepository.GetSupportedMaskMapAsync(activeOnly: true, ct);
            var validatedTargets = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

            // Fail-fast: validate every requested item before mutating AspNetRoleClaims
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

            var replaceResult = await _identityService.ReplaceRolePermissionClaimsAsync(role.Id, validatedTargets, ct);
            if (!replaceResult.Succeeded)
            {
                return new ErrorResponseResult(
                    string.Join(", ", replaceResult.Errors),
                    PermissionConstants.ErrorCodes.ValidationError);
            }

            // Bump global permission epoch in O(1) so all users holding this role get refreshed immediately
            await _cacheService.InvalidateRoleAsync(role.Id, ct);

            var updated = await BuildRolePermissionsVModelAsync(role, activeFunctionsOnly: true, ct);
            return new SuccessResponseResult(updated, "Role permissions updated successfully.");
        }

        public async Task<Dictionary<string, long>> GetRolePermissionMaskMapAsync(
            string roleId,
            CancellationToken ct = default)
        {
            var claims = await _identityService.GetRoleClaimsAsync(roleId, ct);
            var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

            foreach (var claim in claims)
            {
                if (PermissionConstants.TryExtractFunctionId(claim.Type, out var functionId) &&
                    _maskEngine.TryParseMask(claim.Value, out var mask))
                {
                    map[functionId] = map.TryGetValue(functionId, out var existing)
                        ? existing | mask
                        : mask;
                }
            }

            return map;
        }

        private async Task<RolePermissionsVModel> BuildRolePermissionsVModelAsync(
            AppRoleInfo role,
            bool activeFunctionsOnly,
            CancellationToken ct)
        {
            var functions = await _functionRepository.GetAllAsync(activeFunctionsOnly, ct);
            var maskMap = await GetRolePermissionMaskMapAsync(role.Id, ct);

            var items = new List<FunctionPermissionItemVModel>();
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

                var rawMask = maskMap.GetValueOrDefault(fn.Id, 0L);
                var effectiveMask = rawMask & supportedMask;

                items.Add(new FunctionPermissionItemVModel
                {
                    FunctionId = fn.Id,
                    FunctionName = fn.Name,
                    ParentId = fn.ParentId,
                    SortOrder = fn.SortOrder,
                    SupportedMask = supportedMask,
                    PermissionMask = effectiveMask,
                    GrantedActionIds = _maskEngine.ExtractBits(effectiveMask)
                });
            }

            return new RolePermissionsVModel
            {
                RoleId = role.Id,
                RoleName = role.Name,
                IsActive = role.IsActive,
                Permissions = items
            };
        }
    }
}
