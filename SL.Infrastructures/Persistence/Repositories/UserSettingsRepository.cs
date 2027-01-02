using Microsoft.EntityFrameworkCore;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Infrastructures.EntityFramework;

namespace SL.Infrastructures.Persistence.Repositories
{
    public class UserSettingsRepository : IUserSettingsRepository
    {
        private readonly SnapLifeContext _context;

        public UserSettingsRepository(SnapLifeContext context)
        {
            _context = context;
        }

        public Task<UserSettings?> GetByUserIdAsync(string userId, CancellationToken ct = default)
        {
            return _context.UserSettings
                .FirstOrDefaultAsync(x => x.UserId == userId && x.IsActive != false, ct);
        }

        public async Task AddAsync(UserSettings settings, CancellationToken ct = default)
        {
            await _context.UserSettings.AddAsync(settings, ct);
        }
    }
}
