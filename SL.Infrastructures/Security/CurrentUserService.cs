using Microsoft.AspNetCore.Http;
using SL.Domain.Common.Constants;
using SL.Domain.Interfaces.Services;
using System.Security.Claims;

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
                ? User?.FindFirstValue(Strings.JwtClaims.Id) ?? User?.FindFirstValue(ClaimTypes.NameIdentifier)
                : null;

        public string? Email =>
            IsAuthenticated
                ? User?.FindFirstValue(ClaimTypes.Email)
                : null;

        public string? UserName =>
            IsAuthenticated
                ? User?.FindFirstValue(ClaimTypes.Name) ?? User?.FindFirstValue(Strings.JwtClaims.Name)
                : null;
    }
}
