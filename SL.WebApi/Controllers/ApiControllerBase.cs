using Microsoft.AspNetCore.Mvc;
using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;

namespace SL.WebApi.Controllers
{
    [ApiController]
    public abstract class ApiControllerBase : ControllerBase
    {
        protected ActionResult<ResponseResult> ToResponseActionResult(ResponseResult result)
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

        protected IActionResult ToActionResult(ResponseResult result)
        {
            return ToResponseActionResult(result).Result!;
        }
    }
}
