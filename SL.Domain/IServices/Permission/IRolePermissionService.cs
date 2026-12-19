using SL.Domain.Common.Models;
using SL.Domain.VModels.Permission;

namespace SL.Domain.IServices.Permission
{
    public interface IRolePermissionService
    {
        Task<ResponseResult> GetRolePermissionsAsync(string roleId, bool activeFunctionsOnly = true, CancellationToken ct = default);
        Task<ResponseResult> UpdateRolePermissionsAsync(string roleId, UpdateRolePermissionsRequest request, CancellationToken ct = default);
        Task<Dictionary<string, long>> GetRolePermissionMaskMapAsync(string roleId, CancellationToken ct = default);
    }
}
