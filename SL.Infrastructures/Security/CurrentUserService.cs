using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using SL.Domain.Common.Constants;
using SL.Domain.Interfaces.Services;

namespace SL.Infrastructures.Security
{
    public class CurrentUserService : ICurrentUserService
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public CurrentUserService(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

        public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;

        public string? UserId =>
            IsAuthenticated
                ? User?.FindFirstValue(PermissionConstants.JwtClaimTypes.UserId)
                  ?? User?.FindFirstValue(Strings.JwtClaims.Id)
                  ?? User?.FindFirstValue(ClaimTypes.NameIdentifier)
                : null;

        public string? Email =>
            IsAuthenticated
                ? User?.FindFirstValue(ClaimTypes.Email)
                : null;

        public string? UserName =>
            IsAuthenticated
                ? User?.FindFirstValue(ClaimTypes.Name) ?? User?.FindFirstValue(Strings.JwtClaims.Name)
                : null;

        public IReadOnlyList<string> Roles =>
            IsAuthenticated && User != null
                ? User.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                : Array.Empty<string>();

        public string? Jti =>
            IsAuthenticated
                ? User?.FindFirstValue(JwtRegisteredClaimNames.Jti)
                : null;

        public DateTime? TokenExpiresAtUtc
        {
            get
            {
                if (!IsAuthenticated) return null;
                var exp = User?.FindFirstValue(JwtRegisteredClaimNames.Exp);
                if (long.TryParse(exp, out var unixSeconds))
                {
                    return DateTimeOffset.FromUnixTimeSeconds(unixSeconds).UtcDateTime;
                }
                return null;
            }
        }

        public bool IsInRole(string roleName) =>
            IsAuthenticated && !string.IsNullOrWhiteSpace(roleName) && (User?.IsInRole(roleName) == true);
    }
}
