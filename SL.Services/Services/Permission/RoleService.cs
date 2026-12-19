using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices.Permission;
using SL.Domain.VModels.Permission;

namespace SL.Services.Services.Permission
{
    public sealed class RoleService : IRoleService
    {
        private static readonly HashSet<string> ProtectedRoles = new(StringComparer.OrdinalIgnoreCase)
        {
            PermissionConstants.Roles.Administrator,
            PermissionConstants.Roles.Member
        };

        private readonly IIdentityService _identityService;
        private readonly ICurrentUserService _currentUser;
        private readonly IPermissionCacheService _cacheService;

        public RoleService(
            IIdentityService identityService,
            ICurrentUserService currentUser,
            IPermissionCacheService cacheService)
        {
            _identityService = identityService;
            _currentUser = currentUser;
            _cacheService = cacheService;
        }

        public async Task<ResponseResult> GetAllAsync(CancellationToken ct = default)
        {
            var roles = await _identityService.GetAllRolesAsync(ct);
            var data = roles.Select(MapToVModel).ToList();
            return new SuccessResponseResult(data);
        }

        public async Task<ResponseResult> GetByIdAsync(string roleId, CancellationToken ct = default)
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

            return new SuccessResponseResult(MapToVModel(role));
        }

        public async Task<ResponseResult> CreateAsync(RoleCreateRequest request, CancellationToken ct = default)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Name))
            {
                return new ErrorResponseResult("Role Name is required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var trimmedName = request.Name.Trim();
            if (await _identityService.FindRoleByNameAsync(trimmedName, ct) != null)
            {
                return new ErrorResponseResult($"Role '{trimmedName}' already exists.", PermissionConstants.ErrorCodes.Duplicate);
            }

            var (result, role) = await _identityService.CreateRoleAsync(
                trimmedName,
                request.Description,
                request.IsActive,
                _currentUser.UserId,
                ct);

            if (!result.Succeeded || role == null)
            {
                return new ErrorResponseResult(string.Join(", ", result.Errors), PermissionConstants.ErrorCodes.ValidationError);
            }

            await _cacheService.InvalidateRoleAsync(role.Id, ct);
            return new SuccessResponseResult(MapToVModel(role), "Role created successfully.");
        }

        public async Task<ResponseResult> UpdateAsync(string roleId, RoleUpdateRequest request, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(roleId) || request == null || string.IsNullOrWhiteSpace(request.Name))
            {
                return new ErrorResponseResult("RoleId and Name are required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var existing = await _identityService.FindRoleByIdAsync(roleId, ct);
            if (existing == null)
            {
                return new ErrorResponseResult($"Role '{roleId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
            }

            if (ProtectedRoles.Contains(existing.Name) && !request.IsActive)
            {
                return new ErrorResponseResult(
                    $"Cannot disable built-in system role '{existing.Name}'.",
                    PermissionConstants.ErrorCodes.ValidationError);
            }

            var duplicate = await _identityService.FindRoleByNameAsync(request.Name.Trim(), ct);
            if (duplicate != null && !string.Equals(duplicate.Id, existing.Id, StringComparison.Ordinal))
            {
                return new ErrorResponseResult($"Role '{request.Name.Trim()}' already exists.", PermissionConstants.ErrorCodes.Duplicate);
            }

            var (result, updated) = await _identityService.UpdateRoleAsync(
                roleId,
                request.Name.Trim(),
                request.Description,
                request.IsActive,
                _currentUser.UserId,
                ct);

            if (!result.Succeeded || updated == null)
            {
                return new ErrorResponseResult(string.Join(", ", result.Errors), PermissionConstants.ErrorCodes.ValidationError);
            }

            await _cacheService.InvalidateRoleAsync(roleId, ct);
            return new SuccessResponseResult(MapToVModel(updated), "Role updated successfully.");
        }

        public async Task<ResponseResult> DeleteAsync(string roleId, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(roleId))
            {
                return new ErrorResponseResult("RoleId is required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var existing = await _identityService.FindRoleByIdAsync(roleId, ct);
            if (existing == null)
            {
                return new ErrorResponseResult($"Role '{roleId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
            }

            if (ProtectedRoles.Contains(existing.Name))
            {
                return new ErrorResponseResult(
                    $"Cannot delete built-in system role '{existing.Name}'.",
                    PermissionConstants.ErrorCodes.CannotDelete);
            }

            if (existing.UserCount > 0)
            {
                return new ErrorResponseResult(
                    $"Cannot delete Role '{existing.Name}' while {existing.UserCount} user(s) are assigned to it.",
                    PermissionConstants.ErrorCodes.CannotDelete);
            }

            var result = await _identityService.DeleteRoleAsync(roleId, ct);
            if (!result.Succeeded)
            {
                return new ErrorResponseResult(string.Join(", ", result.Errors), PermissionConstants.ErrorCodes.ValidationError);
            }

            await _cacheService.InvalidateRoleAsync(roleId, ct);
            return new SuccessResponseResult("Role deleted successfully.");
        }

        private static RoleVModel MapToVModel(AppRoleInfo role) => new()
        {
            Id = role.Id,
            Name = role.Name,
            Description = role.Description,
            IsActive = role.IsActive,
            UserCount = role.UserCount
        };
    }
}
