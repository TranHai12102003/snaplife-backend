using SL.Domain.Common.Models;
using SL.Domain.VModels.Permission;

namespace SL.Domain.IServices.Permission
{
    public interface IRoleService
    {
        Task<ResponseResult> GetAllAsync(CancellationToken ct = default);
        Task<ResponseResult> GetByIdAsync(string roleId, CancellationToken ct = default);
        Task<ResponseResult> CreateAsync(RoleCreateRequest request, CancellationToken ct = default);
        Task<ResponseResult> UpdateAsync(string roleId, RoleUpdateRequest request, CancellationToken ct = default);
        Task<ResponseResult> DeleteAsync(string roleId, CancellationToken ct = default);
    }
}
