using Microsoft.EntityFrameworkCore;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Infrastructures.EntityFramework;

namespace SL.Infrastructures.Persistence.Repositories
{
    public sealed class RefreshTokenRepository : IRefreshTokenRepository
    {
        private readonly SnapLifeContext _context;

        public RefreshTokenRepository(SnapLifeContext context)
        {
            _context = context;
        }

        public Task<UserRefreshToken?> GetByTokenAsync(string token, CancellationToken ct = default)
        {
            return _context.UserRefreshTokens
                .FirstOrDefaultAsync(rt => rt.Token == token && rt.IsActive == true, ct);
        }

        public async Task AddAsync(UserRefreshToken refreshToken, CancellationToken ct = default)
        {
            await _context.UserRefreshTokens.AddAsync(refreshToken, ct);
        }

        public async Task RevokeAllActiveByUserAsync(string userId, CancellationToken ct = default)
        {
            var activeTokens = await _context.UserRefreshTokens
                .Where(rt => rt.UserId == userId && !rt.IsRevoked && !rt.IsUsed && rt.IsActive == true)
                .ToListAsync(ct);

            foreach (var token in activeTokens)
            {
                token.IsRevoked = true;
                token.UpdatedDate = DateTime.UtcNow;
                token.UpdatedBy = userId;
            }
        }
    }
}
