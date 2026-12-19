using SL.Domain.Entities;
using SL.Domain.VModels.SysVModels;

namespace SL.Services.Mappings
{
    public static class AuthMappings
    {
        public static MeVModel EntityToVModel(
            AppUser entity,
            IList<string>? roles = null,
            string? permissionVersion = null,
            Dictionary<string, long>? effectivePermissions = null)
        {
            return new MeVModel
            {
                Id = entity.Id,
                UserName = entity.UserName,
                Email = entity.Email,
                FirstName = entity.FirstName,
                LastName = entity.LastName,
                FullName = entity.FullName,
                AvatarUrl = entity.AvatarUrl,
                Sex = entity.Sex,
                Birthday = entity.Birthday,
                Address = entity.Address,
                Bio = entity.Bio,
                IsActive = entity.IsActive,
                CreatedDate = entity.CreatedDate,
                Roles = roles ?? new List<string>(),
                PermissionVersion = permissionVersion,
                EffectivePermissions = effectivePermissions != null
                    ? new Dictionary<string, long>(effectivePermissions, StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
            };
        }
    }
}
