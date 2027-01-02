using Moq;
using SL.Domain.Common.Constants;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices.Permission;
using SL.Domain.Security;
using SL.Domain.VModels.Permission;
using SL.Domain.VModels.SysVModels;
using SL.Services.Services.SysServices;
using Xunit;

namespace SL.Tests.Services
{
    public class AuthServiceTests
    {
        private readonly Mock<IIdentityService> _identityMock = new();
        private readonly Mock<ITokenService> _tokenMock = new();
        private readonly Mock<IFileRepository> _fileRepoMock = new();
        private readonly Mock<IRefreshTokenRepository> _refreshTokenRepoMock = new();
        private readonly Mock<IUserPermissionService> _userPermMock = new();
        private readonly Mock<IPermissionCacheService> _cacheMock = new();
        private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
        private readonly Mock<ICurrentUserService> _currentUserMock = new();

        private AuthService CreateSut() => new(
            _identityMock.Object,
            _tokenMock.Object,
            _fileRepoMock.Object,
            _refreshTokenRepoMock.Object,
            _userPermMock.Object,
            _cacheMock.Object,
            _unitOfWorkMock.Object,
            _currentUserMock.Object);

        [Fact]
        public async Task Login_WithValidCredentials_ReturnsBinaryTokenRefreshTokenAndPermissions()
        {
            var user = new AppUser
            {
                Id = "user-1",
                Email = "test@snaplife.dev",
                UserName = "snapuser",
                FirstName = "Snap",
                LastName = "User",
                IsActive = true
            };

            var snapshot = new UserPermissionSnapshot
            {
                UserId = user.Id,
                IsActive = true,
                PermissionVersion = "pver-abc123",
                ActiveRoles = [Strings.StaticRoles.Mem],
                RolePermissionMasks = new() { [Strings.StaticRoles.Mem] = new() { ["POSTS"] = 15 } },
                DirectPermissionMasks = new(),
                EffectivePermissionMasks = new() { ["POSTS"] = 15 }
            };

            _identityMock.Setup(x => x.FindByEmailAsync(user.Email)).ReturnsAsync(user);
            _identityMock.Setup(x => x.CheckPasswordAsync(user.Id, "secret123")).ReturnsAsync(true);
            _userPermMock.Setup(x => x.BuildUserPermissionSnapshotAsync(user.Id, default)).ReturnsAsync(snapshot);
            _tokenMock.Setup(x => x.GenerateBinaryAccessToken(
                    user.Id, user.Email, user.UserName,
                    It.IsAny<IList<string>>(),
                    It.IsAny<BinaryPermissionClaimPayload?>(),
                    "pver-abc123"))
                .Returns(new GeneratedAccessToken("jwt-token-123", "jti-1", DateTime.UtcNow.AddHours(6)));
            _tokenMock.Setup(x => x.GenerateRefreshToken()).Returns("refresh-token-xyz");

            var sut = CreateSut();
            var result = await sut.Login(new LoginVModel { Email = user.Email, Password = "secret123" });

            Assert.True(result.IsSuccess);
            Assert.Equal("jwt-token-123", result.Token);
            Assert.Equal("refresh-token-xyz", result.RefreshToken);
            Assert.Equal("pver-abc123", result.PermissionVersion);
            Assert.NotNull(result.User);
            Assert.Equal("Snap User", result.User!.FullName);
            Assert.Equal(15L, result.User.EffectivePermissions["POSTS"]);
            _refreshTokenRepoMock.Verify(x => x.AddAsync(It.Is<UserRefreshToken>(t => t.Token == "refresh-token-xyz" && t.JwtId == "jti-1"), default), Times.Once);
        }

        [Fact]
        public async Task Login_WhenAccountInactive_ReturnsFailure()
        {
            var user = new AppUser { Id = "user-2", Email = "locked@snaplife.dev", IsActive = false };
            _identityMock.Setup(x => x.FindByEmailAsync(user.Email)).ReturnsAsync(user);

            var sut = CreateSut();
            var result = await sut.Login(new LoginVModel { Email = user.Email, Password = "secret123" });

            Assert.False(result.IsSuccess);
            Assert.Equal(Strings.Messages.InActiveAccount, result.Message);
            Assert.Equal(PermissionConstants.ErrorCodes.UserInactive, result.ErrorCode);
        }

        [Fact]
        public async Task Register_WhenEmailAlreadyExists_ReturnsFailure()
        {
            _identityMock.Setup(x => x.FindByEmailAsync("dup@snaplife.dev"))
                .ReturnsAsync(new AppUser { Id = "existing", Email = "dup@snaplife.dev" });

            var sut = CreateSut();
            var result = await sut.Register(new RegisterVModel
            {
                Email = "dup@snaplife.dev",
                Password = "password123",
                ConfirmPassword = "password123"
            });

            Assert.False(result.IsSuccess);
            Assert.Equal(Strings.Messages.EmailAlreadyExists, result.Message);
        }

        [Fact]
        public async Task RefreshToken_WhenValid_RotatesTokenAndReturnsNewJwt()
        {
            var stored = new UserRefreshToken
            {
                Id = 10,
                UserId = "user-1",
                Token = "old-refresh",
                JwtId = "old-jti",
                IsUsed = false,
                IsRevoked = false,
                ExpiryDate = DateTime.UtcNow.AddDays(5),
                IsActive = true
            };
            var user = new AppUser { Id = "user-1", Email = "u@snaplife.dev", IsActive = true };
            var snapshot = new UserPermissionSnapshot
            {
                UserId = user.Id,
                IsActive = true,
                PermissionVersion = "pver-new",
                ActiveRoles = [Strings.StaticRoles.Mem],
                EffectivePermissionMasks = new() { ["POSTS"] = 7 }
            };

            _refreshTokenRepoMock.Setup(x => x.GetByTokenAsync("old-refresh", default)).ReturnsAsync(stored);
            _identityMock.Setup(x => x.FindByIdAsync("user-1")).ReturnsAsync(user);
            _userPermMock.Setup(x => x.BuildUserPermissionSnapshotAsync("user-1", default)).ReturnsAsync(snapshot);
            _tokenMock.Setup(x => x.GenerateBinaryAccessToken(
                    user.Id, user.Email, user.UserName,
                    It.IsAny<IList<string>>(),
                    It.IsAny<BinaryPermissionClaimPayload?>(),
                    "pver-new"))
                .Returns(new GeneratedAccessToken("new-jwt", "new-jti", DateTime.UtcNow.AddHours(6)));
            _tokenMock.Setup(x => x.GenerateRefreshToken()).Returns("new-refresh");

            var sut = CreateSut();
            var result = await sut.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = "old-refresh" });

            Assert.True(result.IsSuccess);
            Assert.True(stored.IsUsed);
            Assert.Equal("new-jwt", result.Token);
            Assert.Equal("new-refresh", result.RefreshToken);
            Assert.Equal("pver-new", result.PermissionVersion);
            _cacheMock.Verify(x => x.RevokeTokenAsync("old-jti", null, default), Times.Once);
        }

        [Fact]
        public async Task Logout_RevokesCurrentJtiAndRefreshToken()
        {
            var stored = new UserRefreshToken { UserId = "user-1", Token = "rt-1", IsRevoked = false };

            _currentUserMock.Setup(x => x.UserId).Returns("user-1");
            _currentUserMock.Setup(x => x.Jti).Returns("jti-active");
            _currentUserMock.Setup(x => x.TokenExpiresAtUtc).Returns(DateTime.UtcNow.AddMinutes(20));
            _refreshTokenRepoMock.Setup(x => x.GetByTokenAsync("rt-1", default)).ReturnsAsync(stored);

            var sut = CreateSut();
            var result = await sut.LogoutAsync(new LogoutRequest { RefreshToken = "rt-1" });

            Assert.True(result.IsSuccess);
            Assert.True(stored.IsRevoked);
            _cacheMock.Verify(x => x.RevokeTokenAsync("jti-active", It.IsAny<TimeSpan?>(), default), Times.Once);
            _cacheMock.Verify(x => x.InvalidateUserAsync("user-1", default), Times.Once);
        }

        [Fact]
        public async Task ChangePassword_WhenValidationFails_ReturnsValidationError()
        {
            _currentUserMock.Setup(x => x.UserId).Returns("user-1");
            var sut = CreateSut();

            var mismatch = await sut.ChangePasswordAsync(new ChangePasswordRequest
            {
                CurrentPassword = "oldPassword1",
                NewPassword = "newPassword1",
                ConfirmNewPassword = "differentPassword"
            });
            Assert.False(mismatch.IsSuccess);
            Assert.Equal(PermissionConstants.ErrorCodes.ValidationError, mismatch.ErrorCode);

            var tooShort = await sut.ChangePasswordAsync(new ChangePasswordRequest
            {
                CurrentPassword = "oldPassword1",
                NewPassword = "12345",
                ConfirmNewPassword = "12345"
            });
            Assert.False(tooShort.IsSuccess);
            Assert.Equal(PermissionConstants.ErrorCodes.ValidationError, tooShort.ErrorCode);

            var sameAsOld = await sut.ChangePasswordAsync(new ChangePasswordRequest
            {
                CurrentPassword = "samePassword1",
                NewPassword = "samePassword1",
                ConfirmNewPassword = "samePassword1"
            });
            Assert.False(sameAsOld.IsSuccess);
            Assert.Equal(PermissionConstants.ErrorCodes.ValidationError, sameAsOld.ErrorCode);
        }

        [Fact]
        public async Task ChangePassword_WhenCurrentPasswordWrong_ReturnsFailureWithoutRevokingSessions()
        {
            var user = new AppUser { Id = "user-1", Email = "u@snaplife.dev", IsActive = true };
            _currentUserMock.Setup(x => x.UserId).Returns("user-1");
            _identityMock.Setup(x => x.FindByIdAsync("user-1")).ReturnsAsync(user);
            _identityMock
                .Setup(x => x.ChangePasswordAsync("user-1", "wrongOld", "newSecret123"))
                .ReturnsAsync(IdentityOperationResult.Failure("Incorrect password."));

            var sut = CreateSut();
            var result = await sut.ChangePasswordAsync(new ChangePasswordRequest
            {
                CurrentPassword = "wrongOld",
                NewPassword = "newSecret123",
                ConfirmNewPassword = "newSecret123"
            });

            Assert.False(result.IsSuccess);
            Assert.Contains("Incorrect password", result.Message);
            _refreshTokenRepoMock.Verify(x => x.RevokeAllActiveByUserAsync(It.IsAny<string>(), default), Times.Never);
        }

        [Fact]
        public async Task ChangePassword_WhenValid_RevokesAllOldSessionsAndIssuesFreshTokenPair()
        {
            var user = new AppUser
            {
                Id = "user-1",
                Email = "u@snaplife.dev",
                UserName = "snapuser",
                IsActive = true
            };
            var snapshot = new UserPermissionSnapshot
            {
                UserId = user.Id,
                IsActive = true,
                PermissionVersion = "pver-rotated",
                ActiveRoles = [Strings.StaticRoles.Mem],
                EffectivePermissionMasks = new() { ["POSTS"] = 15, ["CHAT"] = 15 }
            };

            _currentUserMock.Setup(x => x.UserId).Returns("user-1");
            _currentUserMock.Setup(x => x.Jti).Returns("old-device-jti");
            _currentUserMock.Setup(x => x.TokenExpiresAtUtc).Returns(DateTime.UtcNow.AddMinutes(30));
            _identityMock.Setup(x => x.FindByIdAsync("user-1")).ReturnsAsync(user);
            _identityMock
                .Setup(x => x.ChangePasswordAsync("user-1", "oldSecret123", "newSecret456"))
                .ReturnsAsync(IdentityOperationResult.Success());
            _userPermMock.Setup(x => x.BuildUserPermissionSnapshotAsync("user-1", default)).ReturnsAsync(snapshot);
            _tokenMock.Setup(x => x.GenerateBinaryAccessToken(
                    user.Id, user.Email, user.UserName,
                    It.IsAny<IList<string>>(),
                    It.IsAny<BinaryPermissionClaimPayload?>(),
                    "pver-rotated"))
                .Returns(new GeneratedAccessToken("fresh-jwt-after-pwd", "fresh-jti", DateTime.UtcNow.AddHours(6)));
            _tokenMock.Setup(x => x.GenerateRefreshToken()).Returns("fresh-refresh-after-pwd");

            var sut = CreateSut();
            var result = await sut.ChangePasswordAsync(new ChangePasswordRequest
            {
                CurrentPassword = "oldSecret123",
                NewPassword = "newSecret456",
                ConfirmNewPassword = "newSecret456"
            });

            Assert.True(result.IsSuccess);
            Assert.Equal("fresh-jwt-after-pwd", result.Token);
            Assert.Equal("fresh-refresh-after-pwd", result.RefreshToken);
            _cacheMock.Verify(x => x.RevokeTokenAsync("old-device-jti", It.IsAny<TimeSpan?>(), default), Times.Once);
            _refreshTokenRepoMock.Verify(x => x.RevokeAllActiveByUserAsync("user-1", default), Times.Once);
            _identityMock.Verify(x => x.UpdateSecurityStampAsync("user-1", default), Times.Once);
            _cacheMock.Verify(x => x.InvalidateUserAsync("user-1", default), Times.Once);
            _refreshTokenRepoMock.Verify(
                x => x.AddAsync(It.Is<UserRefreshToken>(t => t.Token == "fresh-refresh-after-pwd" && t.JwtId == "fresh-jti"), default),
                Times.Once);
        }

        [Fact]
        public async Task DeactivateAccount_WhenPasswordInvalid_ReturnsUnauthenticatedWithoutDeactivating()
        {
            var user = new AppUser { Id = "user-1", Email = "u@snaplife.dev", IsActive = true };
            _currentUserMock.Setup(x => x.UserId).Returns("user-1");
            _identityMock.Setup(x => x.FindByIdAsync("user-1")).ReturnsAsync(user);
            _identityMock.Setup(x => x.CheckPasswordAsync("user-1", "badPwd")).ReturnsAsync(false);

            var sut = CreateSut();
            var result = await sut.DeactivateAccountAsync(new DeactivateAccountRequest { Password = "badPwd" });

            Assert.False(result.IsSuccess);
            Assert.Equal(PermissionConstants.ErrorCodes.Unauthenticated, result.ErrorCode);
            _identityMock.Verify(x => x.SetUserActiveAsync(It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<string?>(), default), Times.Never);
        }

        [Fact]
        public async Task DeactivateAccount_WhenValid_SetsUserInactiveAndRevokesAllTokens()
        {
            var user = new AppUser { Id = "user-1", Email = "u@snaplife.dev", IsActive = true };
            _currentUserMock.Setup(x => x.UserId).Returns("user-1");
            _currentUserMock.Setup(x => x.Jti).Returns("active-jti");
            _currentUserMock.Setup(x => x.TokenExpiresAtUtc).Returns(DateTime.UtcNow.AddMinutes(45));
            _identityMock.Setup(x => x.FindByIdAsync("user-1")).ReturnsAsync(user);
            _identityMock.Setup(x => x.CheckPasswordAsync("user-1", "correctPwd")).ReturnsAsync(true);
            _identityMock
                .Setup(x => x.SetUserActiveAsync("user-1", false, "user-1", default))
                .ReturnsAsync(IdentityOperationResult.Success());

            var sut = CreateSut();
            var result = await sut.DeactivateAccountAsync(new DeactivateAccountRequest { Password = "correctPwd" });

            Assert.True(result.IsSuccess);
            _identityMock.Verify(x => x.SetUserActiveAsync("user-1", false, "user-1", default), Times.Once);
            _cacheMock.Verify(x => x.RevokeTokenAsync("active-jti", It.IsAny<TimeSpan?>(), default), Times.Once);
            _refreshTokenRepoMock.Verify(x => x.RevokeAllActiveByUserAsync("user-1", default), Times.Once);
            _unitOfWorkMock.Verify(x => x.SaveChangesAsync(default), Times.Once);
            _cacheMock.Verify(x => x.InvalidateUserAsync("user-1", default), Times.Once);
        }
    }
}
