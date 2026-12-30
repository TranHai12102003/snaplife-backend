using System.Security.Claims;
using SL.Domain.Common.Constants;

namespace SL.Domain.Security
{
    public static class ClaimsPrincipalExtensions
    {
        private const string JwtSubjectClaimType = "sub";

        /// <summary>
        /// Single source of truth for extracting the authenticated user ID from JWT/SignalR claims.
        /// </summary>
        public static string? GetUserId(this ClaimsPrincipal? principal)
        {
            if (principal == null) return null;

            return principal.FindFirst(PermissionConstants.JwtClaimTypes.UserId)?.Value
                ?? principal.FindFirst(Strings.JwtClaims.Id)?.Value
                ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? principal.FindFirst(JwtSubjectClaimType)?.Value;
        }
    }
}
