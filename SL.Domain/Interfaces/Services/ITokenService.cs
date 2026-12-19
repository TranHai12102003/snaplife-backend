using SL.Domain.Security;

namespace SL.Domain.Interfaces.Services
{
    public sealed record GeneratedAccessToken(string Token, string JwtId, DateTime ExpiresAtUtc);

    public interface ITokenService
    {
        string GenerateAccessToken(string userId, string? email, string? userName, IList<string>? roles = null);

        GeneratedAccessToken GenerateBinaryAccessToken(
            string userId,
            string? email,
            string? userName,
            IList<string>? roles,
            BinaryPermissionClaimPayload? permissionPayload,
            string? permissionVersion);

        string GenerateRefreshToken();
    }
}
