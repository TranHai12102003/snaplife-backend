using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SL.Domain.Common.Constants;
using SL.Domain.Configurations;
using SL.Domain.Interfaces.Services;
using SL.Domain.Security;

namespace SL.Infrastructures.Security
{
    public class JwtTokenService : ITokenService
    {
        private readonly JwtSettings _jwtSettings;

        public JwtTokenService(IOptions<JwtSettings> jwtOptions)
        {
            _jwtSettings = jwtOptions.Value;
        }

        public string GenerateAccessToken(string userId, string? email, string? userName, IList<string>? roles = null)
        {
            return GenerateBinaryAccessToken(userId, email, userName, roles, permissionPayload: null, permissionVersion: null).Token;
        }

        public GeneratedAccessToken GenerateBinaryAccessToken(
            string userId,
            string? email,
            string? userName,
            IList<string>? roles,
            BinaryPermissionClaimPayload? permissionPayload,
            string? permissionVersion)
        {
            var jti = Guid.NewGuid().ToString("N");
            var expiresAtUtc = DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes);

            var claims = new List<Claim>
            {
                new(JwtRegisteredClaimNames.Sub, userId),
                new(JwtRegisteredClaimNames.Jti, jti),
                new(PermissionConstants.JwtClaimTypes.UserId, userId),
                new(Strings.JwtClaims.Id, userId),
                new(ClaimTypes.NameIdentifier, userId),
                new(Strings.JwtClaims.Name, userName ?? string.Empty),
                new(ClaimTypes.Name, userName ?? string.Empty),
                new(ClaimTypes.Email, email ?? string.Empty),
            };

            if (roles != null && roles.Count > 0)
            {
                foreach (var role in roles)
                {
                    claims.Add(new Claim(ClaimTypes.Role, role));
                }
            }

            if (permissionPayload != null)
            {
                var serialized = BinaryPermissionClaimSerializer.Serialize(
                    permissionPayload.Roles,
                    permissionPayload.Direct);
                claims.Add(new Claim(PermissionConstants.JwtClaimTypes.BinaryPermissions, serialized));
            }

            if (!string.IsNullOrWhiteSpace(permissionVersion))
            {
                claims.Add(new Claim(PermissionConstants.JwtClaimTypes.PermissionVersion, permissionVersion));
            }

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Key));
            var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: _jwtSettings.Issuer,
                audience: _jwtSettings.Audience,
                claims: claims,
                expires: expiresAtUtc,
                signingCredentials: credentials);

            return new GeneratedAccessToken(
                new JwtSecurityTokenHandler().WriteToken(token),
                jti,
                expiresAtUtc);
        }

        public string GenerateRefreshToken()
        {
            var randomBytes = RandomNumberGenerator.GetBytes(64);
            return Convert.ToBase64String(randomBytes)
                .Replace('+', '-')
                .Replace('/', '_')
                .TrimEnd('=');
        }
    }
}
