using Moq;
using SL.Domain.Common.Constants;
using SL.Domain.Engine;
using SL.Domain.Entities;
using SL.Domain.Enums;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices.Permission;
using SL.Domain.VModels.Permission;
using SL.Services.Services.Permission;
using Xunit;

namespace SL.Tests.Permission
{
    public class PermissionServicesTests
    {
        private readonly IPermissionMaskEngine _engine = new PermissionMaskEngine();

        [Fact]
        public async Task RolePermissionService_Update_RejectsUnsupportedActionBits()
        {
            var identityMock = new Mock<IIdentityService>();
            var fnRepoMock = new Mock<IFunctionRepository>();
            var cacheMock = new Mock<IPermissionCacheService>();

            identityMock.Setup(x => x.FindRoleByIdAsync("role-1", default))
                .ReturnsAsync(new AppRoleInfo("role-1", "Member", null, true, 5));

            // FILES only supports View(1) | Create(2) | Delete(8) = 11 (NOT Edit=4)
            fnRepoMock.Setup(x => x.GetSupportedMaskMapAsync(true, default))
                .ReturnsAsync(new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase) { ["FILES"] = 11 });

            var sut = new RolePermissionService(identityMock.Object, fnRepoMock.Object, _engine, cacheMock.Object);

            var result = await sut.UpdateRolePermissionsAsync("role-1", new UpdateRolePermissionsRequest
            {
                Permissions = [new PermissionEntryRequest { FunctionId = "FILES", PermissionMask = 15 }] // includes Edit(4)
            });

            Assert.False(result.IsSuccess);
            Assert.Equal(PermissionConstants.ErrorCodes.ValidationError, result.ErrorCode);
            identityMock.Verify(x => x.ReplaceRolePermissionClaimsAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, long>>(), default), Times.Never);
        }

        [Fact]
        public async Task RolePermissionService_Update_WhenValid_ReplacesClaimsAndInvalidatesCacheEpoch()
        {
            var identityMock = new Mock<IIdentityService>();
            var fnRepoMock = new Mock<IFunctionRepository>();
            var cacheMock = new Mock<IPermissionCacheService>();

            identityMock.Setup(x => x.FindRoleByIdAsync("role-1", default))
                .ReturnsAsync(new AppRoleInfo("role-1", "Member", null, true, 5));
            fnRepoMock.Setup(x => x.GetSupportedMaskMapAsync(true, default))
                .ReturnsAsync(new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase) { ["POSTS"] = 271 });
            fnRepoMock.Setup(x => x.GetAllAsync(true, default))
                .ReturnsAsync([new AppFunction { Id = "POSTS", Name = "Posts", IsActive = true }]);
            identityMock.Setup(x => x.ReplaceRolePermissionClaimsAsync("role-1", It.IsAny<Dictionary<string, long>>(), default))
                .ReturnsAsync(IdentityOperationResult.Success());
            identityMock.Setup(x => x.GetRoleClaimsAsync("role-1", default))
                .ReturnsAsync([new IdentityClaimItem("perm:POSTS", "15")]);

            var sut = new RolePermissionService(identityMock.Object, fnRepoMock.Object, _engine, cacheMock.Object);

            var result = await sut.UpdateRolePermissionsAsync("role-1", new UpdateRolePermissionsRequest
            {
                Permissions = [new PermissionEntryRequest { FunctionId = "POSTS", PermissionMask = 15 }]
            });

            Assert.True(result.IsSuccess);
            cacheMock.Verify(x => x.InvalidateRoleAsync("role-1", default), Times.Once);
        }

        [Fact]
        public async Task UserPermissionService_BuildSnapshot_CombinesActiveRolesAndDirectMask_IgnoresDisabledRole()
        {
            var identityMock = new Mock<IIdentityService>();
            var rolePermMock = new Mock<IRolePermissionService>();
            var fnRepoMock = new Mock<IFunctionRepository>();
            var rtRepoMock = new Mock<IRefreshTokenRepository>();
            var uowMock = new Mock<IUnitOfWork>();
            var cacheMock = new Mock<IPermissionCacheService>();
            var currentUserMock = new Mock<ICurrentUserService>();

            identityMock.Setup(x => x.GetUserSecurityStateAsync("u1", default))
                .ReturnsAsync(new UserSecurityStateInfo("u1", true, false, "stamp-1"));
            fnRepoMock.Setup(x => x.GetSupportedMaskMapAsync(true, default))
                .ReturnsAsync(new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
                {
                    ["POSTS"] = (long)(ActionType.View | ActionType.Create | ActionType.Edit | ActionType.Delete | ActionType.Lock)
                });
            identityMock.Setup(x => x.GetRolesAsync("u1"))
                .ReturnsAsync(["Member", "DisabledRole"]);
            identityMock.Setup(x => x.GetAllRolesAsync(default))
                .ReturnsAsync([
                    new AppRoleInfo("r-mem", "Member", null, true, 1),
                    new AppRoleInfo("r-dis", "DisabledRole", null, false, 1)
                ]);
            rolePermMock.Setup(x => x.GetRolePermissionMaskMapAsync("r-mem", default))
                .ReturnsAsync(new Dictionary<string, long> { ["POSTS"] = (long)(ActionType.View | ActionType.Create) }); // 3
            identityMock.Setup(x => x.GetUserClaimsAsync("u1", default))
                .ReturnsAsync([new IdentityClaimItem("perm:POSTS", ((long)ActionType.Delete).ToString())]); // 8

            var sut = new UserPermissionService(
                identityMock.Object,
                rolePermMock.Object,
                fnRepoMock.Object,
                rtRepoMock.Object,
                uowMock.Object,
                _engine,
                cacheMock.Object,
                currentUserMock.Object);

            var snapshot = await sut.BuildUserPermissionSnapshotAsync("u1");

            Assert.NotNull(snapshot);
            Assert.Equal(["Member"], snapshot!.ActiveRoles);
            Assert.Equal(11L, snapshot.EffectivePermissionMasks["POSTS"]); // View(1) | Create(2) | Delete(8)
            Assert.False(string.IsNullOrWhiteSpace(snapshot.PermissionVersion));
            rolePermMock.Verify(x => x.GetRolePermissionMaskMapAsync("r-dis", default), Times.Never);
        }

        [Fact]
        public async Task ActionService_Create_RejectsNonPowerOfTwoBit()
        {
            var actionRepoMock = new Mock<IActionRepository>();
            var uowMock = new Mock<IUnitOfWork>();
            var cacheMock = new Mock<IPermissionCacheService>();

            var sut = new ActionService(actionRepoMock.Object, _engine, uowMock.Object, cacheMock.Object);
            var result = await sut.CreateAsync(new ActionCreateRequest { Id = 6, Name = "Invalid" });

            Assert.False(result.IsSuccess);
            Assert.Equal(PermissionConstants.ErrorCodes.ValidationError, result.ErrorCode);
            actionRepoMock.Verify(x => x.AddAsync(It.IsAny<AppAction>(), default), Times.Never);
        }
    }
}
