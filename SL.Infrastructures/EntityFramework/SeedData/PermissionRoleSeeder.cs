using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using SL.Domain.Common.Constants;
using SL.Infrastructures.Identity;

namespace SL.Infrastructures.EntityFramework.SeedData
{
    /// <summary>
    /// Idempotently seeds default system roles (Administrator, Moderator, Member) and their
    /// default binary permission claims ("perm:{FunctionCode}") into AspNetRoleClaims.
    /// Existing claims already customized by an administrator are preserved.
    /// </summary>
    public static class PermissionRoleSeeder
    {
        private static readonly Dictionary<string, string> RoleDescriptions = new(StringComparer.OrdinalIgnoreCase)
        {
            [PermissionConstants.Roles.Administrator] = "System Administrator with full access",
            [PermissionConstants.Roles.Moderator]     = "Content & User Moderator",
            [PermissionConstants.Roles.Member]        = "Regular SnapLife Member"
        };

        public static async Task SeedAsync(RoleManager<AspNetRoles> roleManager)
        {
            var matrix = PermissionSeedData.GetDefaultRolePermissionMatrix();

            foreach (var (roleName, functionMasks) in matrix)
            {
                var role = await roleManager.FindByNameAsync(roleName);
                if (role == null)
                {
                    role = new AspNetRoles
                    {
                        Name = roleName,
                        NormalizedName = roleName.ToUpperInvariant(),
                        Description = RoleDescriptions.GetValueOrDefault(roleName, roleName),
                        IsActive = true,
                        CreatedDate = DateTime.UtcNow
                    };
                    var createResult = await roleManager.CreateAsync(role);
                    if (!createResult.Succeeded)
                    {
                        continue;
                    }
                }

                var existingClaims = await roleManager.GetClaimsAsync(role);
                var existingPermTypes = new HashSet<string>(
                    existingClaims
                        .Where(c => c.Type.StartsWith(PermissionConstants.ClaimPrefix, StringComparison.OrdinalIgnoreCase))
                        .Select(c => c.Type),
                    StringComparer.OrdinalIgnoreCase);

                foreach (var (functionCode, mask) in functionMasks)
                {
                    var claimType = PermissionConstants.BuildClaimType(functionCode);
                    if (!existingPermTypes.Contains(claimType))
                    {
                        await roleManager.AddClaimAsync(
                            role,
                            new Claim(claimType, mask.ToString(CultureInfo.InvariantCulture)));
                    }
                }
            }
        }
    }
}
