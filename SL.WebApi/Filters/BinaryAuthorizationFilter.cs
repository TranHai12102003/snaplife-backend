using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Engine;
using SL.Domain.Interfaces.Services;
using SL.Domain.Security;

namespace SL.WebApi.Filters
{
    /// <summary>
    /// Executes the 9-step fail-closed Binary Permission authorization pipeline for [BinaryAuthorize]:
    ///   1. Verify Authentication (HTTP 401 if unauthenticated or revoked/stale PermissionVersion).
    ///   2. Strictly deserialize "bp" Permission Claims (cached per-request in HttpContext.Items).
    ///   3. Extract FunctionCode &amp; Required ActionValue bitmask.
    ///   4. Resolve Role PermissionMask (scoped to RoleName or Grant-Only OR across all active Roles).
    ///   5. Resolve User Direct PermissionMask and combine via Bitwise OR.
    ///   6. Evaluate (EffectiveMask &amp; RequiredMask) == RequiredMask via IPermissionMaskEngine.
    ///   7. Allow request or short-circuit with HTTP 403 Forbidden.
    /// </summary>
    public sealed class BinaryAuthorizationFilter : IAsyncAuthorizationFilter
    {
        public const string ParsedPayloadHttpContextKey = "__SnapLife_BinaryPermission_ParsedPayload";

        public BinaryPermissionRequirement Requirement { get; }

        private readonly IPermissionMaskEngine _maskEngine;
        private readonly BinaryPermissionOptions _options;
        private readonly IBinaryPermissionRuntimeResolver? _runtimeResolver;

        public BinaryAuthorizationFilter(
            BinaryPermissionRequirement requirement,
            IPermissionMaskEngine maskEngine,
            IOptions<BinaryPermissionOptions>? options = null,
            IBinaryPermissionRuntimeResolver? runtimeResolver = null)
        {
            Requirement = requirement ?? throw new ArgumentNullException(nameof(requirement));
            _maskEngine = maskEngine ?? throw new ArgumentNullException(nameof(maskEngine));
            _options = options?.Value ?? new BinaryPermissionOptions();
            _runtimeResolver = runtimeResolver;
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            if (HasAllowAnonymous(context))
            {
                return;
            }

            var httpContext = context.HttpContext;
            var user = httpContext.User;

            // Step 1: Verify Authentication -> HTTP 401 Unauthorized
            if (user?.Identity?.IsAuthenticated != true)
            {
                SetUnauthorized(
                    context,
                    PermissionConstants.ErrorCodes.Unauthenticated,
                    "Authentication is required to access this resource.");
                return;
            }

            // Step 2: Real-time security state validation (jti Revocation / IsActive / PermissionVersion)
            if (_options.EnableSecurityStateValidation && _runtimeResolver is not null)
            {
                var securityResult = await _runtimeResolver.ValidateTokenSecurityStateAsync(user, httpContext.RequestAborted);
                if (!securityResult.IsValid)
                {
                    SetUnauthorized(
                        context,
                        securityResult.ErrorCode ?? PermissionConstants.ErrorCodes.TokenRevoked,
                        securityResult.Message ?? "Access token is no longer valid. Please refresh your token.");
                    return;
                }
            }

            // Step 3: Strictly parse Permission Claims (cached once per HTTP request)
            var payload = await ResolvePermissionPayloadAsync(httpContext, user);
            if (payload is null)
            {
                SetForbidden(
                    context,
                    PermissionConstants.ErrorCodes.InvalidPermissionClaims,
                    "Permission claims are missing or invalid.");
                return;
            }

            // Step 4: Extract FunctionCode & Required ActionValue
            var functionCode = Requirement.FunctionCode;
            var requiredMask = Requirement.ActionValue;

            if (string.IsNullOrWhiteSpace(functionCode) || requiredMask <= 0)
            {
                SetForbidden(
                    context,
                    PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission,
                    "Invalid authorization requirement.");
                return;
            }

            // Step 5 & 6: Extract User Direct & Role PermissionMasks and combine via OR
            var userDirectMask = payload.Direct.TryGetValue(functionCode, out var dm) ? dm : 0L;

            long effectiveMask;
            if (!string.IsNullOrWhiteSpace(Requirement.RoleName))
            {
                long? specificRoleMask = null;
                if (payload.Roles.TryGetValue(Requirement.RoleName, out var roleFunctions))
                {
                    specificRoleMask = roleFunctions.TryGetValue(functionCode, out var rm) ? rm : 0L;
                }

                effectiveMask = _maskEngine.CombineForRoleScope(
                    specificRoleMask,
                    userDirectMask,
                    _options.IncludeUserDirectWhenRoleSpecified);
            }
            else
            {
                var roleMasks = payload.Roles.Values
                    .Select(fnMap => fnMap.TryGetValue(functionCode, out var rm) ? rm : 0L);

                effectiveMask = _maskEngine.CombineGrantOnly(roleMasks, userDirectMask);
            }

            // Step 7: Bitwise AND evaluation (EffectiveMask & RequiredMask) == RequiredMask
            if (!_maskEngine.HasPermission(effectiveMask, requiredMask))
            {
                SetForbidden(
                    context,
                    PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission,
                    $"Bạn không có quyền thực hiện thao tác này ({functionCode}, mask: {requiredMask}).");
                return;
            }
        }

        private async Task<BinaryPermissionClaimPayload?> ResolvePermissionPayloadAsync(
            HttpContext httpContext,
            ClaimsPrincipal user)
        {
            if (httpContext.Items.TryGetValue(ParsedPayloadHttpContextKey, out var cached) &&
                cached is BinaryPermissionClaimPayload cachedPayload)
            {
                return cachedPayload;
            }

            var bpClaim = user.FindFirst(PermissionConstants.JwtClaimTypes.BinaryPermissions)?.Value;
            if (!BinaryPermissionClaimSerializer.TryDeserialize(bpClaim, out var payload) || payload is null)
            {
                return null;
            }

            if (payload.IsCacheBacked)
            {
                var userId = user.FindFirst(PermissionConstants.JwtClaimTypes.UserId)?.Value
                    ?? user.FindFirst(Strings.JwtClaims.Id)?.Value
                    ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                if (_runtimeResolver is null || string.IsNullOrWhiteSpace(userId))
                {
                    return null;
                }

                payload = await _runtimeResolver.ResolveCacheBackedPermissionsAsync(userId, httpContext.RequestAborted);
                if (payload is null)
                {
                    return null;
                }
            }

            httpContext.Items[ParsedPayloadHttpContextKey] = payload;
            return payload;
        }

        private static bool HasAllowAnonymous(AuthorizationFilterContext context)
        {
            if (context.ActionDescriptor?.EndpointMetadata is { } metadata)
            {
                for (var i = 0; i < metadata.Count; i++)
                {
                    if (metadata[i] is IAllowAnonymous)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void SetUnauthorized(AuthorizationFilterContext context, string errorCode, string message)
        {
            context.Result = new UnauthorizedObjectResult(new ErrorResponseResult(message, errorCode));
        }

        private static void SetForbidden(AuthorizationFilterContext context, string errorCode, string message)
        {
            context.Result = new ObjectResult(new ErrorResponseResult(message, errorCode))
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
        }
    }
}
