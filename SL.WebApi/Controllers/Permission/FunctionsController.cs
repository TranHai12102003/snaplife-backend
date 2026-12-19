using Microsoft.AspNetCore.Mvc;
using SL.Domain.Common.Constants;
using SL.Domain.Enums;
using SL.Domain.IServices.Permission;
using SL.Domain.VModels.Permission;
using SL.WebApi.Attributes;

namespace SL.WebApi.Controllers.Permission
{
    [Route("api/admin/functions")]
    public sealed class FunctionsController : PermissionControllerBase
    {
        private readonly IFunctionService _functionService;

        public FunctionsController(IFunctionService functionService)
        {
            _functionService = functionService;
        }

        [HttpGet]
        [BinaryAuthorize(PermissionConstants.Functions.FunctionsManagement, ActionType.View)]
        public async Task<IActionResult> GetAll([FromQuery] bool activeOnly = false, CancellationToken ct = default)
        {
            return ToActionResult(await _functionService.GetAllAsync(activeOnly, ct));
        }

        [HttpGet("tree")]
        [BinaryAuthorize(PermissionConstants.Functions.FunctionsManagement, ActionType.View)]
        public async Task<IActionResult> GetTree([FromQuery] bool activeOnly = false, CancellationToken ct = default)
        {
            return ToActionResult(await _functionService.GetTreeAsync(activeOnly, ct));
        }

        [HttpGet("{id}")]
        [BinaryAuthorize(PermissionConstants.Functions.FunctionsManagement, ActionType.View)]
        public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
        {
            return ToActionResult(await _functionService.GetByIdAsync(id, ct));
        }

        [HttpPost]
        [BinaryAuthorize(PermissionConstants.Functions.FunctionsManagement, ActionType.Create)]
        public async Task<IActionResult> Create([FromBody] FunctionCreateRequest request, CancellationToken ct = default)
        {
            return ToActionResult(await _functionService.CreateAsync(request, ct));
        }

        [HttpPut("{id}")]
        [BinaryAuthorize(PermissionConstants.Functions.FunctionsManagement, ActionType.Edit)]
        public async Task<IActionResult> Update(string id, [FromBody] FunctionUpdateRequest request, CancellationToken ct = default)
        {
            return ToActionResult(await _functionService.UpdateAsync(id, request, ct));
        }

        [HttpDelete("{id}")]
        [BinaryAuthorize(PermissionConstants.Functions.FunctionsManagement, ActionType.Delete)]
        public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
        {
            return ToActionResult(await _functionService.DeleteAsync(id, ct));
        }

        [HttpPut("{id}/actions")]
        [BinaryAuthorize(PermissionConstants.Functions.FunctionsManagement, ActionType.Edit)]
        public async Task<IActionResult> AssignActions(
            string id,
            [FromBody] AssignActionsToFunctionRequest request,
            CancellationToken ct = default)
        {
            return ToActionResult(await _functionService.AssignActionsAsync(id, request, ct));
        }
    }
}
