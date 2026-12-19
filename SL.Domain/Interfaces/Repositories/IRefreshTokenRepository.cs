using SL.Domain.Entities;

namespace SL.Domain.Interfaces.Repositories
{
    public interface IRefreshTokenRepository
    {
        Task<UserRefreshToken?> GetByTokenAsync(string token, CancellationToken ct = default);
        Task AddAsync(UserRefreshToken refreshToken, CancellationToken ct = default);
        Task RevokeAllActiveByUserAsync(string userId, CancellationToken ct = default);
    }
}
