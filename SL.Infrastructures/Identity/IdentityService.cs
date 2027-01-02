using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Services;
using SL.Domain.VModels.Permission;
using SL.Infrastructures.EntityFramework;

namespace SL.Infrastructures.Identity
{
    public class IdentityService : IIdentityService
    {
        private readonly UserManager<AspNetUsers> _userManager;
        private readonly RoleManager<AspNetRoles> _roleManager;
        private readonly SnapLifeContext _context;

        public IdentityService(
            UserManager<AspNetUsers> userManager,
            RoleManager<AspNetRoles> roleManager,
            SnapLifeContext context)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _context = context;
        }

        public async Task<AppUser?> FindByIdAsync(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            return user?.ToAppUser();
        }

        public async Task<AppUser?> FindByEmailAsync(string email)
        {
            var user = await _userManager.FindByEmailAsync(email);
            return user?.ToAppUser();
        }

        public async Task<AppUser?> FindByUserNameAsync(string userName)
        {
            var user = await _userManager.FindByNameAsync(userName);
            return user?.ToAppUser();
        }

        public async Task<Dictionary<string, AppUser>> FindByIdsAsync(IEnumerable<string> userIds)
        {
            var distinctIds = userIds.Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();
            if (distinctIds.Count == 0) return new Dictionary<string, AppUser>();

            var users = await _context.Users
                .AsNoTracking()
                .Where(u => distinctIds.Contains(u.Id))
                .ToListAsync();

            return users.ToDictionary(u => u.Id, u => u.ToAppUser());
        }

        public async Task<bool> CheckPasswordAsync(string userId, string password)
        {
            var user = await _userManager.FindByIdAsync(userId);
            return user != null && await _userManager.CheckPasswordAsync(user, password);
        }

        public async Task<IdentityOperationResult> ChangePasswordAsync(
            string userId,
            string currentPassword,
            string newPassword)
        {
            var entity = await _userManager.FindByIdAsync(userId);
            if (entity == null) return IdentityOperationResult.Failure("User not found.");

            var result = await _userManager.ChangePasswordAsync(entity, currentPassword, newPassword);
            if (!result.Succeeded)
            {
                return IdentityOperationResult.Failure(result.Errors.Select(e => e.Description).ToArray());
            }

            entity.UpdatedDate = DateTime.UtcNow;
            entity.UpdatedBy = userId;
            await _userManager.UpdateAsync(entity);

            return IdentityOperationResult.Success();
        }

        public async Task<IList<string>> GetRolesAsync(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return new List<string>();
            return await _userManager.GetRolesAsync(user);
        }

        public async Task<(IdentityOperationResult Result, AppUser? User)> CreateUserAsync(AppUser newUser, string password)
        {
            var entity = new AspNetUsers
            {
                UserName = newUser.UserName,
                Email = newUser.Email,
                FirstName = newUser.FirstName,
                LastName = newUser.LastName,
                IsActive = newUser.IsActive ?? true,
                CreatedDate = newUser.CreatedDate ?? DateTime.UtcNow
            };

            var createResult = await _userManager.CreateAsync(entity, password);
            if (!createResult.Succeeded)
            {
                return (
                    IdentityOperationResult.Failure(createResult.Errors.Select(e => e.Description).ToArray()),
                    null);
            }

            return (IdentityOperationResult.Success(), entity.ToAppUser());
        }

        public async Task EnsureRoleAndAssignAsync(string userId, string roleName, string? roleDescription = null)
        {
            if (!await _roleManager.RoleExistsAsync(roleName))
            {
                await _roleManager.CreateAsync(new AspNetRoles
                {
                    Name = roleName,
                    NormalizedName = roleName.ToUpperInvariant(),
                    Description = roleDescription ?? roleName
                });
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user != null)
            {
                await _userManager.AddToRoleAsync(user, roleName);
            }
        }

        public async Task<IdentityOperationResult> UpdateProfileAsync(AppUser user)
        {
            var entity = await _userManager.FindByIdAsync(user.Id);
            if (entity == null) return IdentityOperationResult.Failure("User not found.");

            entity.FirstName = user.FirstName;
            entity.LastName = user.LastName;
            entity.AvatarUrl = user.AvatarUrl;
            entity.Bio = user.Bio;
            entity.Address = user.Address;
            entity.Sex = user.Sex;
            entity.Birthday = user.Birthday;
            entity.IsPrivate = user.IsPrivate;
            entity.UpdatedDate = user.UpdatedDate ?? DateTime.UtcNow;
            entity.UpdatedBy = user.UpdatedBy;

            var result = await _userManager.UpdateAsync(entity);
            return result.Succeeded
                ? IdentityOperationResult.Success()
                : IdentityOperationResult.Failure(result.Errors.Select(e => e.Description).ToArray());
        }

        public async Task<IdentityOperationResult> UpdateAvatarAsync(string userId, string avatarPath, string updatedBy)
        {
            var entity = await _userManager.FindByIdAsync(userId);
            if (entity == null) return IdentityOperationResult.Failure("User not found.");

            entity.AvatarUrl = avatarPath;
            entity.UpdatedDate = DateTime.UtcNow;
            entity.UpdatedBy = updatedBy;

            var result = await _userManager.UpdateAsync(entity);
            return result.Succeeded
                ? IdentityOperationResult.Success()
                : IdentityOperationResult.Failure(result.Errors.Select(e => e.Description).ToArray());
        }

        public async Task<IdentityOperationResult> UpdateCoverImageAsync(string userId, string coverPath, string updatedBy)
        {
            var entity = await _userManager.FindByIdAsync(userId);
            if (entity == null) return IdentityOperationResult.Failure("User not found.");

            entity.CoverImageUrl = coverPath;
            entity.UpdatedDate = DateTime.UtcNow;
            entity.UpdatedBy = updatedBy;

            var result = await _userManager.UpdateAsync(entity);
            return result.Succeeded
                ? IdentityOperationResult.Success()
                : IdentityOperationResult.Failure(result.Errors.Select(e => e.Description).ToArray());
        }

        public async Task IncrementPostsCountAsync(string userId, int delta)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return;

            user.PostsCount = Math.Max(0, user.PostsCount + delta);
        }

        public async Task UpdateFollowCountersAsync(string sourceUserId, string targetUserId, int delta)
        {
            var sourceUser = await _context.Users.FindAsync(sourceUserId);
            var targetUser = await _context.Users.FindAsync(targetUserId);

            if (sourceUser != null)
            {
                sourceUser.FollowingCount = Math.Max(0, sourceUser.FollowingCount + delta);
            }

            if (targetUser != null)
            {
                targetUser.FollowersCount = Math.Max(0, targetUser.FollowersCount + delta);
            }
        }

        // ==================== Role & Binary Permission Operations (Phase BP-2) ====================

        public async Task<List<AppRoleInfo>> GetAllRolesAsync(CancellationToken ct = default)
        {
            var roles = await _context.Roles
                .AsNoTracking()
                .OrderBy(r => r.Name)
                .ToListAsync(ct);

            var roleCounts = await _context.UserRoles
                .AsNoTracking()
                .GroupBy(ur => ur.RoleId)
                .Select(g => new { RoleId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.RoleId, x => x.Count, ct);

            return roles.Select(r => new AppRoleInfo(
                r.Id,
                r.Name ?? string.Empty,
                r.Description,
                r.IsActive != false,
                roleCounts.GetValueOrDefault(r.Id, 0))).ToList();
        }

        public async Task<AppRoleInfo?> FindRoleByIdAsync(string roleId, CancellationToken ct = default)
        {
            var role = await _roleManager.FindByIdAsync(roleId);
            if (role == null) return null;

            var count = await _context.UserRoles.CountAsync(ur => ur.RoleId == role.Id, ct);
            return new AppRoleInfo(role.Id, role.Name ?? string.Empty, role.Description, role.IsActive != false, count);
        }

        public async Task<AppRoleInfo?> FindRoleByNameAsync(string roleName, CancellationToken ct = default)
        {
            var role = await _roleManager.FindByNameAsync(roleName);
            if (role == null) return null;

            var count = await _context.UserRoles.CountAsync(ur => ur.RoleId == role.Id, ct);
            return new AppRoleInfo(role.Id, role.Name ?? string.Empty, role.Description, role.IsActive != false, count);
        }

        public async Task<(IdentityOperationResult Result, AppRoleInfo? Role)> CreateRoleAsync(
            string name,
            string? description,
            bool isActive,
            string? createdBy,
            CancellationToken ct = default)
        {
            var entity = new AspNetRoles
            {
                Name = name.Trim(),
                NormalizedName = name.Trim().ToUpperInvariant(),
                Description = description?.Trim(),
                IsActive = isActive,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = createdBy
            };

            var createResult = await _roleManager.CreateAsync(entity);
            if (!createResult.Succeeded)
            {
                return (
                    IdentityOperationResult.Failure(createResult.Errors.Select(e => e.Description).ToArray()),
                    null);
            }

            return (
                IdentityOperationResult.Success(),
                new AppRoleInfo(entity.Id, entity.Name ?? string.Empty, entity.Description, entity.IsActive != false, 0));
        }

        public async Task<(IdentityOperationResult Result, AppRoleInfo? Role)> UpdateRoleAsync(
            string roleId,
            string name,
            string? description,
            bool isActive,
            string? updatedBy,
            CancellationToken ct = default)
        {
            var entity = await _roleManager.FindByIdAsync(roleId);
            if (entity == null)
            {
                return (IdentityOperationResult.Failure("Role not found."), null);
            }

            entity.Name = name.Trim();
            entity.NormalizedName = name.Trim().ToUpperInvariant();
            entity.Description = description?.Trim();
            entity.IsActive = isActive;
            entity.UpdatedDate = DateTime.UtcNow;
            entity.UpdatedBy = updatedBy;

            var updateResult = await _roleManager.UpdateAsync(entity);
            if (!updateResult.Succeeded)
            {
                return (
                    IdentityOperationResult.Failure(updateResult.Errors.Select(e => e.Description).ToArray()),
                    null);
            }

            var count = await _context.UserRoles.CountAsync(ur => ur.RoleId == entity.Id, ct);
            return (
                IdentityOperationResult.Success(),
                new AppRoleInfo(entity.Id, entity.Name ?? string.Empty, entity.Description, entity.IsActive != false, count));
        }

        public async Task<IdentityOperationResult> DeleteRoleAsync(string roleId, CancellationToken ct = default)
        {
            var entity = await _roleManager.FindByIdAsync(roleId);
            if (entity == null)
            {
                return IdentityOperationResult.Failure("Role not found.");
            }

            var deleteResult = await _roleManager.DeleteAsync(entity);
            return deleteResult.Succeeded
                ? IdentityOperationResult.Success()
                : IdentityOperationResult.Failure(deleteResult.Errors.Select(e => e.Description).ToArray());
        }

        public async Task<IReadOnlyList<IdentityClaimItem>> GetRoleClaimsAsync(string roleId, CancellationToken ct = default)
        {
            var role = await _roleManager.FindByIdAsync(roleId);
            if (role == null) return Array.Empty<IdentityClaimItem>();

            var claims = await _roleManager.GetClaimsAsync(role);
            return claims.Select(c => new IdentityClaimItem(c.Type, c.Value)).ToList();
        }

        public async Task<IdentityOperationResult> ReplaceRolePermissionClaimsAsync(
            string roleId,
            Dictionary<string, long> functionMasks,
            CancellationToken ct = default)
        {
            var role = await _roleManager.FindByIdAsync(roleId);
            if (role == null)
            {
                return IdentityOperationResult.Failure("Role not found.");
            }

            var existingClaims = await _roleManager.GetClaimsAsync(role);
            foreach (var claim in existingClaims)
            {
                if (PermissionConstants.TryExtractFunctionId(claim.Type, out var fnId) &&
                    functionMasks.ContainsKey(fnId))
                {
                    await _roleManager.RemoveClaimAsync(role, claim);
                }
            }

            foreach (var (functionId, mask) in functionMasks)
            {
                if (mask > 0)
                {
                    var addResult = await _roleManager.AddClaimAsync(
                        role,
                        new Claim(PermissionConstants.BuildClaimType(functionId), mask.ToString(CultureInfo.InvariantCulture)));
                    if (!addResult.Succeeded)
                    {
                        return IdentityOperationResult.Failure(addResult.Errors.Select(e => e.Description).ToArray());
                    }
                }
            }

            return IdentityOperationResult.Success();
        }

        public async Task<IReadOnlyList<IdentityClaimItem>> GetUserClaimsAsync(string userId, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return Array.Empty<IdentityClaimItem>();

            var claims = await _userManager.GetClaimsAsync(user);
            return claims.Select(c => new IdentityClaimItem(c.Type, c.Value)).ToList();
        }

        public async Task<IdentityOperationResult> ReplaceUserPermissionClaimsAsync(
            string userId,
            Dictionary<string, long> functionMasks,
            CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return IdentityOperationResult.Failure("User not found.");
            }

            var existingClaims = await _userManager.GetClaimsAsync(user);
            var claimsToRemove = existingClaims
                .Where(c => PermissionConstants.TryExtractFunctionId(c.Type, out var fnId) && functionMasks.ContainsKey(fnId))
                .ToList();

            if (claimsToRemove.Count > 0)
            {
                var removeResult = await _userManager.RemoveClaimsAsync(user, claimsToRemove);
                if (!removeResult.Succeeded)
                {
                    return IdentityOperationResult.Failure(removeResult.Errors.Select(e => e.Description).ToArray());
                }
            }

            var claimsToAdd = functionMasks
                .Where(kv => kv.Value > 0)
                .Select(kv => new Claim(
                    PermissionConstants.BuildClaimType(kv.Key),
                    kv.Value.ToString(CultureInfo.InvariantCulture)))
                .ToList();

            if (claimsToAdd.Count > 0)
            {
                var addResult = await _userManager.AddClaimsAsync(user, claimsToAdd);
                if (!addResult.Succeeded)
                {
                    return IdentityOperationResult.Failure(addResult.Errors.Select(e => e.Description).ToArray());
                }
            }

            return IdentityOperationResult.Success();
        }

        public async Task<IdentityOperationResult> SetUserRolesAsync(
            string userId,
            IEnumerable<string> roleNames,
            CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return IdentityOperationResult.Failure("User not found.");
            }

            var targetRoles = roleNames
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .Select(r => r.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var currentRoles = await _userManager.GetRolesAsync(user);
            var toRemove = currentRoles.Except(targetRoles, StringComparer.OrdinalIgnoreCase).ToList();
            var toAdd = targetRoles.Except(currentRoles, StringComparer.OrdinalIgnoreCase).ToList();

            if (toRemove.Count > 0)
            {
                var removeResult = await _userManager.RemoveFromRolesAsync(user, toRemove);
                if (!removeResult.Succeeded)
                {
                    return IdentityOperationResult.Failure(removeResult.Errors.Select(e => e.Description).ToArray());
                }
            }

            if (toAdd.Count > 0)
            {
                var addResult = await _userManager.AddToRolesAsync(user, toAdd);
                if (!addResult.Succeeded)
                {
                    return IdentityOperationResult.Failure(addResult.Errors.Select(e => e.Description).ToArray());
                }
            }

            return IdentityOperationResult.Success();
        }

        public async Task<UserSecurityStateInfo?> GetUserSecurityStateAsync(string userId, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return null;

            var isLockedOut = user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow;
            return new UserSecurityStateInfo(
                user.Id,
                user.IsActive == true,
                isLockedOut,
                user.SecurityStamp ?? string.Empty);
        }

        public async Task UpdateSecurityStampAsync(string userId, CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user != null)
            {
                await _userManager.UpdateSecurityStampAsync(user);
            }
        }

        public async Task<IdentityOperationResult> SetUserActiveAsync(
            string userId,
            bool isActive,
            string? updatedBy,
            CancellationToken ct = default)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return IdentityOperationResult.Failure("User not found.");
            }

            user.IsActive = isActive;
            user.LockoutEnd = isActive ? null : DateTimeOffset.MaxValue;
            user.UpdatedDate = DateTime.UtcNow;
            user.UpdatedBy = updatedBy;

            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                return IdentityOperationResult.Failure(updateResult.Errors.Select(e => e.Description).ToArray());
            }

            await _userManager.UpdateSecurityStampAsync(user);
            return IdentityOperationResult.Success();
        }

        public async Task<PaginationModel<AdminUserSummaryVModel>> GetAdminUsersAsync(
            BaseFilterParams filter,
            CancellationToken ct = default)
        {
            var pageNumber = Math.Max(1, filter.PageNumber);
            var pageSize = Math.Clamp(filter.PageSize, 1, 100);

            var query = _context.Users.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(filter.SearchString))
            {
                var keyword = filter.SearchString.Trim().ToLower();
                query = query.Where(u =>
                    (u.Email != null && u.Email.ToLower().Contains(keyword)) ||
                    (u.UserName != null && u.UserName.ToLower().Contains(keyword)) ||
                    (u.FirstName != null && u.FirstName.ToLower().Contains(keyword)) ||
                    (u.LastName != null && u.LastName.ToLower().Contains(keyword)));
            }

            if (filter.IsActive.HasValue)
            {
                query = query.Where(u => u.IsActive == filter.IsActive.Value);
            }

            var totalRecords = await query.CountAsync(ct);

            var users = await query
                .OrderByDescending(u => u.CreatedDate)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(ct);

            var userIds = users.Select(u => u.Id).ToList();

            var rolePairs = await (
                from ur in _context.UserRoles.AsNoTracking()
                join r in _context.Roles.AsNoTracking() on ur.RoleId equals r.Id
                where userIds.Contains(ur.UserId)
                select new { ur.UserId, RoleName = r.Name ?? string.Empty }
            ).ToListAsync(ct);

            var rolesByUser = rolePairs
                .GroupBy(x => x.UserId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.RoleName).OrderBy(n => n).ToList());

            var directClaimCounts = await _context.UserClaims
                .AsNoTracking()
                .Where(c => userIds.Contains(c.UserId) && c.ClaimType != null && c.ClaimType.StartsWith(PermissionConstants.ClaimPrefix))
                .GroupBy(c => c.UserId)
                .Select(g => new { UserId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.UserId, x => x.Count, ct);

            var records = users.Select(u => new AdminUserSummaryVModel
            {
                Id = u.Id,
                UserName = u.UserName,
                Email = u.Email,
                FullName = u.FullName,
                AvatarUrl = u.AvatarUrl,
                IsActive = u.IsActive == true,
                Roles = rolesByUser.GetValueOrDefault(u.Id, new List<string>()),
                DirectPermissionCount = directClaimCounts.GetValueOrDefault(u.Id, 0),
                CreatedDate = u.CreatedDate
            }).ToList();

            return new PaginationModel<AdminUserSummaryVModel>
            {
                TotalRecords = totalRecords,
                Records = records
            };
        }
    }
}
