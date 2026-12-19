using SL.Domain.Common.Models;
using SL.Domain.VModels.Permission;

namespace SL.Domain.IServices.Permission
{
    public interface IFunctionService
    {
        Task<ResponseResult> GetAllAsync(bool activeOnly = false, CancellationToken ct = default);
        Task<ResponseResult> GetTreeAsync(bool activeOnly = false, CancellationToken ct = default);
        Task<ResponseResult> GetByIdAsync(string functionId, CancellationToken ct = default);
        Task<ResponseResult> CreateAsync(FunctionCreateRequest request, CancellationToken ct = default);
        Task<ResponseResult> UpdateAsync(string functionId, FunctionUpdateRequest request, CancellationToken ct = default);
        Task<ResponseResult> DeleteAsync(string functionId, CancellationToken ct = default);
        Task<ResponseResult> AssignActionsAsync(string functionId, AssignActionsToFunctionRequest request, CancellationToken ct = default);
    }
}
