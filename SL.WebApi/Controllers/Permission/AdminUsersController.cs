using Microsoft.AspNetCore.Mvc;
using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Enums;
using SL.Domain.IServices.Permission;
using SL.Domain.VModels.Permission;
using SL.WebApi.Attributes;

namespace SL.WebApi.Controllers.Permission
{
    [Route("api/admin/users")]
    public sealed class AdminUsersController : PermissionControllerBase
    {
        private readonly IUserPermissionService _userPermissionService;

        public AdminUsersController(IUserPermissionService userPermissionService)
        {
            _userPermissionService = userPermissionService;
        }

        [HttpGet]
        [BinaryAuthorize(PermissionConstants.Functions.Users, ActionType.View)]
        public async Task<IActionResult> GetAll([FromQuery] BaseFilterParams filter, CancellationToken ct = default)
        {
            return ToActionResult(await _userPermissionService.GetAdminUsersAsync(filter, ct));
        }

        [HttpGet("{userId}/permissions")]
        [BinaryAuthorize(PermissionConstants.Functions.Users, ActionType.View)]
        public async Task<IActionResult> GetPermissions(
            string userId,
            [FromQuery] bool activeFunctionsOnly = true,
            CancellationToken ct = default)
        {
            return ToActionResult(await _userPermissionService.GetUserPermissionsAsync(userId, activeFunctionsOnly, ct));
        }

        [HttpPut("{userId}/permissions")]
        [BinaryAuthorize(PermissionConstants.Functions.Users, ActionType.AssignRevoke)]
        public async Task<IActionResult> UpdatePermissions(
            string userId,
            [FromBody] UpdateUserPermissionsRequest request,
            CancellationToken ct = default)
        {
            return ToActionResult(await _userPermissionService.UpdateUserPermissionsAsync(userId, request, ct));
        }

        [HttpPut("{userId}/roles")]
        [BinaryAuthorize(PermissionConstants.Functions.Users, ActionType.AssignRevoke)]
        public async Task<IActionResult> AssignRoles(
            string userId,
            [FromBody] AssignRolesToUserRequest request,
            CancellationToken ct = default)
        {
            return ToActionResult(await _userPermissionService.AssignRolesToUserAsync(userId, request, ct));
        }

        [HttpPut("{userId}/active")]
        [BinaryAuthorize(PermissionConstants.Functions.Users, ActionType.Activate)]
        public async Task<IActionResult> SetActive(
            string userId,
            [FromBody] SetUserActiveRequest request,
            CancellationToken ct = default)
        {
            return ToActionResult(await _userPermissionService.SetUserActiveAsync(userId, request, ct));
        }
    }
}
