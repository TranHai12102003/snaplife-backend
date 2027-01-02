using SL.Domain.Entities;

namespace SL.Domain.Interfaces.Repositories
{
    public interface IUserSettingsRepository
    {
        Task<UserSettings?> GetByUserIdAsync(string userId, CancellationToken ct = default);
        Task AddAsync(UserSettings settings, CancellationToken ct = default);
    }
}
