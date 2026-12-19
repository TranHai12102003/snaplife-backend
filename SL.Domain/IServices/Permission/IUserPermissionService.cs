using SL.Domain.Common.Models;
using SL.Domain.VModels.Permission;

namespace SL.Domain.IServices.Permission
{
    public interface IUserPermissionService
    {
        Task<ResponseResult> GetAdminUsersAsync(BaseFilterParams filter, CancellationToken ct = default);
        Task<ResponseResult> GetUserPermissionsAsync(string userId, bool activeFunctionsOnly = true, CancellationToken ct = default);
        Task<ResponseResult> UpdateUserPermissionsAsync(string userId, UpdateUserPermissionsRequest request, CancellationToken ct = default);
        Task<ResponseResult> AssignRolesToUserAsync(string userId, AssignRolesToUserRequest request, CancellationToken ct = default);
        Task<ResponseResult> SetUserActiveAsync(string userId, SetUserActiveRequest request, CancellationToken ct = default);
        Task<UserPermissionSnapshot?> BuildUserPermissionSnapshotAsync(string userId, CancellationToken ct = default);
    }
}
