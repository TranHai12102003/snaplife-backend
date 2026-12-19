using SL.Domain.Common.Models;
using SL.Domain.VModels.Permission;

namespace SL.Domain.IServices.Permission
{
    public interface IActionService
    {
        Task<ResponseResult> GetAllAsync(bool activeOnly = false, CancellationToken ct = default);
        Task<ResponseResult> GetByIdAsync(long actionId, CancellationToken ct = default);
        Task<ResponseResult> CreateAsync(ActionCreateRequest request, CancellationToken ct = default);
        Task<ResponseResult> UpdateAsync(long actionId, ActionUpdateRequest request, CancellationToken ct = default);
        Task<ResponseResult> DeleteAsync(long actionId, CancellationToken ct = default);
    }
}
