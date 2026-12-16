using Moq;
using SL.Domain.Common.Constants;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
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
        private readonly Mock<ICurrentUserService> _currentUserMock = new();

        private AuthService CreateSut() => new(
            _identityMock.Object,
            _tokenMock.Object,
            _fileRepoMock.Object,
            _currentUserMock.Object);

        [Fact]
        public async Task Login_WithValidCredentials_ReturnsTokenAndUser()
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

            _identityMock.Setup(x => x.FindByEmailAsync(user.Email)).ReturnsAsync(user);
            _identityMock.Setup(x => x.CheckPasswordAsync(user.Id, "secret123")).ReturnsAsync(true);
            _identityMock.Setup(x => x.GetRolesAsync(user.Id)).ReturnsAsync(new List<string> { Strings.StaticRoles.Mem });
            _tokenMock.Setup(x => x.GenerateAccessToken(user.Id, user.Email, user.UserName, It.IsAny<IList<string>>()))
                .Returns("jwt-token-123");

            var sut = CreateSut();
            var result = await sut.Login(new LoginVModel { Email = user.Email, Password = "secret123" });

            Assert.True(result.IsSuccess);
            Assert.Equal("jwt-token-123", result.Token);
            Assert.NotNull(result.User);
            Assert.Equal("Snap User", result.User!.FullName);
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
    }
}
