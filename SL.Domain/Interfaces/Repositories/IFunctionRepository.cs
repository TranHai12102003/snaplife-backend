using SL.Domain.Entities;

namespace SL.Domain.Interfaces.Repositories
{
    public interface IFunctionRepository
    {
        Task<List<AppFunction>> GetAllAsync(bool activeOnly = false, CancellationToken ct = default);
        Task<AppFunction?> GetByIdAsync(string functionId, bool includeActions = false, CancellationToken ct = default);
        Task<bool> ExistsAsync(string functionId, CancellationToken ct = default);
        Task<bool> HasChildrenAsync(string functionId, CancellationToken ct = default);
        Task AddAsync(AppFunction function, CancellationToken ct = default);
        void Remove(AppFunction function);
        Task<Dictionary<string, long>> GetSupportedMaskMapAsync(bool activeOnly = true, CancellationToken ct = default);
        Task ReplaceFunctionActionsAsync(string functionId, IEnumerable<long> actionIds, CancellationToken ct = default);
    }
}
