using System.Security.Claims;
using SL.Domain.Security;
using SL.Domain.VModels.Permission;

namespace SL.Domain.Interfaces.Services
{
    public interface IBinaryPermissionRuntimeResolver
    {
        Task<TokenSecurityValidationResult> ValidateTokenSecurityStateAsync(
            ClaimsPrincipal principal,
            CancellationToken ct = default);

        Task<BinaryPermissionClaimPayload?> ResolveCacheBackedPermissionsAsync(
            string userId,
            CancellationToken ct = default);
    }
}
