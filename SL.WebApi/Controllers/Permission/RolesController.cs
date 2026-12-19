using Microsoft.AspNetCore.Mvc;
using SL.Domain.Common.Constants;
using SL.Domain.Enums;
using SL.Domain.IServices.Permission;
using SL.Domain.VModels.Permission;
using SL.WebApi.Attributes;

namespace SL.WebApi.Controllers.Permission
{
    [Route("api/admin/roles")]
    public sealed class RolesController : PermissionControllerBase
    {
        private readonly IRoleService _roleService;
        private readonly IRolePermissionService _rolePermissionService;

        public RolesController(
            IRoleService roleService,
            IRolePermissionService rolePermissionService)
        {
            _roleService = roleService;
            _rolePermissionService = rolePermissionService;
        }

        [HttpGet]
        [BinaryAuthorize(PermissionConstants.Functions.Roles, ActionType.View)]
        public async Task<IActionResult> GetAll(CancellationToken ct = default)
        {
            return ToActionResult(await _roleService.GetAllAsync(ct));
        }

        [HttpGet("{roleId}")]
        [BinaryAuthorize(PermissionConstants.Functions.Roles, ActionType.View)]
        public async Task<IActionResult> GetById(string roleId, CancellationToken ct = default)
        {
            return ToActionResult(await _roleService.GetByIdAsync(roleId, ct));
        }

        [HttpPost]
        [BinaryAuthorize(PermissionConstants.Functions.Roles, ActionType.Create)]
        public async Task<IActionResult> Create([FromBody] RoleCreateRequest request, CancellationToken ct = default)
        {
            return ToActionResult(await _roleService.CreateAsync(request, ct));
        }

        [HttpPut("{roleId}")]
        [BinaryAuthorize(PermissionConstants.Functions.Roles, ActionType.Edit)]
        public async Task<IActionResult> Update(string roleId, [FromBody] RoleUpdateRequest request, CancellationToken ct = default)
        {
            return ToActionResult(await _roleService.UpdateAsync(roleId, request, ct));
        }

        [HttpDelete("{roleId}")]
        [BinaryAuthorize(PermissionConstants.Functions.Roles, ActionType.Delete)]
        public async Task<IActionResult> Delete(string roleId, CancellationToken ct = default)
        {
            return ToActionResult(await _roleService.DeleteAsync(roleId, ct));
        }

        [HttpGet("{roleId}/permissions")]
        [BinaryAuthorize(PermissionConstants.Functions.Roles, ActionType.View)]
        public async Task<IActionResult> GetPermissions(
            string roleId,
            [FromQuery] bool activeFunctionsOnly = true,
            CancellationToken ct = default)
        {
            return ToActionResult(await _rolePermissionService.GetRolePermissionsAsync(roleId, activeFunctionsOnly, ct));
        }

        [HttpPut("{roleId}/permissions")]
        [BinaryAuthorize(PermissionConstants.Functions.Roles, ActionType.AssignRevoke)]
        public async Task<IActionResult> UpdatePermissions(
            string roleId,
            [FromBody] UpdateRolePermissionsRequest request,
            CancellationToken ct = default)
        {
            return ToActionResult(await _rolePermissionService.UpdateRolePermissionsAsync(roleId, request, ct));
        }
    }
}
