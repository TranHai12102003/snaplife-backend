using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Services;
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
    }
}
