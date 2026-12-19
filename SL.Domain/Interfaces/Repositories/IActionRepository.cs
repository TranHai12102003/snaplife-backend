using SL.Domain.Entities;

namespace SL.Domain.Interfaces.Repositories
{
    public interface IActionRepository
    {
        Task<List<AppAction>> GetAllAsync(bool activeOnly = false, CancellationToken ct = default);
        Task<AppAction?> GetByIdAsync(long actionId, CancellationToken ct = default);
        Task<bool> ExistsAsync(long actionId, CancellationToken ct = default);
        Task<bool> IsInUseAsync(long actionId, CancellationToken ct = default);
        Task AddAsync(AppAction action, CancellationToken ct = default);
        void Remove(AppAction action);
    }
}
