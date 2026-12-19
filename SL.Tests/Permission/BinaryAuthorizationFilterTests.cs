using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Moq;
using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Engine;
using SL.Domain.Enums;
using SL.Domain.Interfaces.Services;
using SL.Domain.Security;
using SL.Domain.VModels.Permission;
using SL.WebApi.Attributes;
using SL.WebApi.Filters;
using Xunit;

namespace SL.Tests.Permission
{
    public class BinaryAuthorizationFilterTests
    {
        private readonly IPermissionMaskEngine _engine = new PermissionMaskEngine();

        private static AuthorizationFilterContext CreateContext(ClaimsPrincipal user, bool allowAnonymous = false)
        {
            var httpContext = new DefaultHttpContext { User = user };
            var actionDescriptor = new ActionDescriptor
            {
                EndpointMetadata = allowAnonymous ? [new AllowAnonymousAttribute()] : []
            };
            var actionContext = new ActionContext(httpContext, new RouteData(), actionDescriptor);
            return new AuthorizationFilterContext(actionContext, new List<IFilterMetadata>());
        }

        private static ClaimsPrincipal CreateAuthenticatedPrincipal(string bpClaimValue, string pver = "v1", string userId = "u1")
        {
            var identity = new ClaimsIdentity(
                [
                    new Claim(PermissionConstants.JwtClaimTypes.UserId, userId),
                    new Claim(PermissionConstants.JwtClaimTypes.BinaryPermissions, bpClaimValue),
                    new Claim(PermissionConstants.JwtClaimTypes.PermissionVersion, pver)
                ],
                authenticationType: "Bearer");
            return new ClaimsPrincipal(identity);
        }

        [Fact]
        public async Task Filter_WhenUnauthenticated_Returns401()
        {
            var req = new BinaryPermissionRequirement(PermissionConstants.Functions.Posts, (long)ActionType.Create);
            var filter = new BinaryAuthorizationFilter(req, _engine);
            var context = CreateContext(new ClaimsPrincipal(new ClaimsIdentity()));

            await filter.OnAuthorizationAsync(context);

            var result = Assert.IsType<UnauthorizedObjectResult>(context.Result);
            var body = Assert.IsType<ErrorResponseResult>(result.Value);
            Assert.Equal(PermissionConstants.ErrorCodes.Unauthenticated, body.ErrorCode);
        }

        [Fact]
        public async Task Filter_WhenAllowAnonymous_AllowsThrough()
        {
            var req = new BinaryPermissionRequirement(PermissionConstants.Functions.Posts, (long)ActionType.View);
            var filter = new BinaryAuthorizationFilter(req, _engine);
            var context = CreateContext(new ClaimsPrincipal(new ClaimsIdentity()), allowAnonymous: true);

            await filter.OnAuthorizationAsync(context);

            Assert.Null(context.Result);
        }

        [Fact]
        public async Task Filter_WhenPermissionVersionMismatch_Returns401WithMismatchCode()
        {
            var resolverMock = new Mock<IBinaryPermissionRuntimeResolver>();
            resolverMock.Setup(x => x.ValidateTokenSecurityStateAsync(It.IsAny<ClaimsPrincipal>(), default))
                .ReturnsAsync(TokenSecurityValidationResult.Invalid(
                    PermissionConstants.ErrorCodes.PermissionVersionMismatch,
                    "Stale permissions"));

            var bp = BinaryPermissionClaimSerializer.Serialize(
                new() { ["Member"] = new() { ["POSTS"] = 15 } },
                new());

            var req = new BinaryPermissionRequirement(PermissionConstants.Functions.Posts, (long)ActionType.Create);
            var filter = new BinaryAuthorizationFilter(req, _engine, Options.Create(new BinaryPermissionOptions()), resolverMock.Object);
            var context = CreateContext(CreateAuthenticatedPrincipal(bp, "old-pver"));

            await filter.OnAuthorizationAsync(context);

            var result = Assert.IsType<UnauthorizedObjectResult>(context.Result);
            var body = Assert.IsType<ErrorResponseResult>(result.Value);
            Assert.Equal(PermissionConstants.ErrorCodes.PermissionVersionMismatch, body.ErrorCode);
        }

        [Fact]
        public async Task Filter_CreateAndDeleteSeparation_AllowsCreateAndForbidsDelete()
        {
            // User only has View(1) | Create(2) = 3 on POSTS
            var bp = BinaryPermissionClaimSerializer.Serialize(
                new() { ["Member"] = new() { ["POSTS"] = (long)(ActionType.View | ActionType.Create) } },
                new());
            var options = Options.Create(new BinaryPermissionOptions { EnableSecurityStateValidation = false });

            // Create -> Allowed
            var createFilter = new BinaryAuthorizationFilter(
                new BinaryPermissionRequirement(PermissionConstants.Functions.Posts, (long)ActionType.Create),
                _engine, options);
            var createCtx = CreateContext(CreateAuthenticatedPrincipal(bp));
            await createFilter.OnAuthorizationAsync(createCtx);
            Assert.Null(createCtx.Result);

            // Delete -> 403 Forbidden
            var deleteFilter = new BinaryAuthorizationFilter(
                new BinaryPermissionRequirement(PermissionConstants.Functions.Posts, (long)ActionType.Delete),
                _engine, options);
            var deleteCtx = CreateContext(CreateAuthenticatedPrincipal(bp));
            await deleteFilter.OnAuthorizationAsync(deleteCtx);

            var obj = Assert.IsType<ObjectResult>(deleteCtx.Result);
            Assert.Equal(StatusCodes.Status403Forbidden, obj.StatusCode);
            var body = Assert.IsType<ErrorResponseResult>(obj.Value);
            Assert.Equal(PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission, body.ErrorCode);
        }

        [Fact]
        public async Task Filter_GrantOnlyOr_MergesRoleAndDirectPermission()
        {
            // Role grants View(1), Direct grants Delete(8) -> Delete should pass
            var bp = BinaryPermissionClaimSerializer.Serialize(
                new() { ["Member"] = new() { ["POSTS"] = (long)ActionType.View } },
                new() { ["POSTS"] = (long)ActionType.Delete });
            var options = Options.Create(new BinaryPermissionOptions { EnableSecurityStateValidation = false });

            var filter = new BinaryAuthorizationFilter(
                new BinaryPermissionRequirement(PermissionConstants.Functions.Posts, (long)ActionType.Delete),
                _engine, options);
            var ctx = CreateContext(CreateAuthenticatedPrincipal(bp));

            await filter.OnAuthorizationAsync(ctx);
            Assert.Null(ctx.Result);
        }

        [Fact]
        public async Task Filter_RoleScoped_DeniesUserWithoutRequiredRoleEvenWithDirectMask()
        {
            var bp = BinaryPermissionClaimSerializer.Serialize(
                new() { ["Member"] = new() { ["ROLES"] = 511 } },
                new() { ["ROLES"] = 511 });
            var options = Options.Create(new BinaryPermissionOptions { EnableSecurityStateValidation = false });

            var attr = new BinaryAuthorizeAttribute(PermissionConstants.Functions.Roles, ActionType.AssignRevoke)
            {
                RoleName = PermissionConstants.Roles.Administrator
            };
            var requirement = Assert.IsType<BinaryPermissionRequirement>(Assert.Single(attr.Arguments!));

            var filter = new BinaryAuthorizationFilter(requirement, _engine, options);
            var ctx = CreateContext(CreateAuthenticatedPrincipal(bp));

            await filter.OnAuthorizationAsync(ctx);

            var obj = Assert.IsType<ObjectResult>(ctx.Result);
            Assert.Equal(StatusCodes.Status403Forbidden, obj.StatusCode);
        }

        [Fact]
        public async Task Filter_CacheBackedMode_ResolvesViaRuntimeResolver()
        {
            var resolverMock = new Mock<IBinaryPermissionRuntimeResolver>();
            resolverMock.Setup(x => x.ValidateTokenSecurityStateAsync(It.IsAny<ClaimsPrincipal>(), default))
                .ReturnsAsync(TokenSecurityValidationResult.Valid());
            resolverMock.Setup(x => x.ResolveCacheBackedPermissionsAsync("u1", default))
                .ReturnsAsync(new BinaryPermissionClaimPayload
                {
                    Roles = new() { ["Administrator"] = new() { ["USERS"] = (long)ActionType.Activate } },
                    Direct = new()
                });

            var cacheModeBp = "{\"r\":{},\"u\":{},\"m\":\"cache\"}";
            var filter = new BinaryAuthorizationFilter(
                new BinaryPermissionRequirement(PermissionConstants.Functions.Users, (long)ActionType.Activate),
                _engine,
                Options.Create(new BinaryPermissionOptions()),
                resolverMock.Object);

            var ctx = CreateContext(CreateAuthenticatedPrincipal(cacheModeBp, "v1", "u1"));
            await filter.OnAuthorizationAsync(ctx);

            Assert.Null(ctx.Result);
            resolverMock.Verify(x => x.ResolveCacheBackedPermissionsAsync("u1", default), Times.Once);
        }
    }
}
