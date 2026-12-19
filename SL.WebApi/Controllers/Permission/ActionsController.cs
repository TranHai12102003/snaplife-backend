using Microsoft.AspNetCore.Mvc;
using SL.Domain.Common.Constants;
using SL.Domain.Enums;
using SL.Domain.IServices.Permission;
using SL.Domain.VModels.Permission;
using SL.WebApi.Attributes;

namespace SL.WebApi.Controllers.Permission
{
    [Route("api/admin/actions")]
    public sealed class ActionsController : PermissionControllerBase
    {
        private readonly IActionService _actionService;

        public ActionsController(IActionService actionService)
        {
            _actionService = actionService;
        }

        [HttpGet]
        [BinaryAuthorize(PermissionConstants.Functions.ActionsManagement, ActionType.View)]
        public async Task<IActionResult> GetAll([FromQuery] bool activeOnly = false, CancellationToken ct = default)
        {
            return ToActionResult(await _actionService.GetAllAsync(activeOnly, ct));
        }

        [HttpGet("{id:long}")]
        [BinaryAuthorize(PermissionConstants.Functions.ActionsManagement, ActionType.View)]
        public async Task<IActionResult> GetById(long id, CancellationToken ct = default)
        {
            return ToActionResult(await _actionService.GetByIdAsync(id, ct));
        }

        [HttpPost]
        [BinaryAuthorize(PermissionConstants.Functions.ActionsManagement, ActionType.Create)]
        public async Task<IActionResult> Create([FromBody] ActionCreateRequest request, CancellationToken ct = default)
        {
            return ToActionResult(await _actionService.CreateAsync(request, ct));
        }

        [HttpPut("{id:long}")]
        [BinaryAuthorize(PermissionConstants.Functions.ActionsManagement, ActionType.Edit)]
        public async Task<IActionResult> Update(long id, [FromBody] ActionUpdateRequest request, CancellationToken ct = default)
        {
            return ToActionResult(await _actionService.UpdateAsync(id, request, ct));
        }

        [HttpDelete("{id:long}")]
        [BinaryAuthorize(PermissionConstants.Functions.ActionsManagement, ActionType.Delete)]
        public async Task<IActionResult> Delete(long id, CancellationToken ct = default)
        {
            return ToActionResult(await _actionService.DeleteAsync(id, ct));
        }
    }
}
