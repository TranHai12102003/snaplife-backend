using Microsoft.AspNetCore.Mvc;
using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;

namespace SL.WebApi.Controllers.Permission
{
    [ApiController]
    public abstract class PermissionControllerBase : ControllerBase
    {
        protected IActionResult ToActionResult(ResponseResult result)
        {
            if (result.IsSuccess)
            {
                return Ok(result);
            }

            return result.ErrorCode switch
            {
                PermissionConstants.ErrorCodes.NotFound => NotFound(result),
                PermissionConstants.ErrorCodes.Duplicate => Conflict(result),
                PermissionConstants.ErrorCodes.CannotDelete => Conflict(result),
                PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission => StatusCode(StatusCodes.Status403Forbidden, result),
                PermissionConstants.ErrorCodes.Unauthenticated => Unauthorized(result),
                _ => BadRequest(result)
            };
        }
    }
}
