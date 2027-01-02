using Moq;
using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.VModels.User;
using SL.Services.Services;
using Xunit;

namespace SL.Tests.Services
{
    public class UserSettingsServiceTests
    {
        private readonly Mock<IIdentityService> _identityMock = new();
        private readonly Mock<IUserQueryRepository> _userQueryRepoMock = new();
        private readonly Mock<IRelationshipRepository> _relationshipRepoMock = new();
        private readonly Mock<IUserSettingsRepository> _userSettingsRepoMock = new();
        private readonly Mock<INotificationRepository> _notificationRepoMock = new();
        private readonly Mock<IUnitOfWork> _uowMock = new();
        private readonly Mock<ICurrentUserService> _currentUserMock = new();

        private UserService CreateUserSut() => new(
            _identityMock.Object,
            _userQueryRepoMock.Object,
            _relationshipRepoMock.Object,
            _userSettingsRepoMock.Object,
            _uowMock.Object,
            _currentUserMock.Object);

        private RelationshipService CreateRelationshipSut() => new(
            _relationshipRepoMock.Object,
            _identityMock.Object,
            _notificationRepoMock.Object,
            _uowMock.Object,
            _currentUserMock.Object);

        [Fact]
        public async Task GetSettingsAsync_WhenNoRecordExists_ReturnsUserIsPrivateAndNullBudget()
        {
            _currentUserMock.Setup(x => x.UserId).Returns("user-1");
            _identityMock.Setup(x => x.FindByIdAsync("user-1"))
                .ReturnsAsync(new AppUser { Id = "user-1", IsActive = true, IsPrivate = true });
            _userSettingsRepoMock.Setup(x => x.GetByUserIdAsync("user-1", default))
                .ReturnsAsync((UserSettings?)null);

            var sut = CreateUserSut();
            var res = await sut.GetSettingsAsync();

            Assert.True(res.IsSuccess);
            var data = Assert.IsType<UserSettingsVModel>(res.Data);
            Assert.True(data.IsPrivate);
            Assert.Null(data.MonthlyExpenseBudget);
        }

        [Fact]
        public async Task UpdateSettingsAsync_RejectsZeroOrNegativeMonthlyBudget()
        {
            _currentUserMock.Setup(x => x.UserId).Returns("user-1");

            var sut = CreateUserSut();
            var zeroRes = await sut.UpdateSettingsAsync(new UpdateUserSettingsRequest
            {
                MonthlyExpenseBudget = 0
            });
            Assert.False(zeroRes.IsSuccess);
            Assert.Equal(PermissionConstants.ErrorCodes.ValidationError, zeroRes.ErrorCode);

            var negRes = await sut.UpdateSettingsAsync(new UpdateUserSettingsRequest
            {
                MonthlyExpenseBudget = -100000
            });
            Assert.False(negRes.IsSuccess);
            Assert.Equal(PermissionConstants.ErrorCodes.ValidationError, negRes.ErrorCode);
        }

        [Fact]
        public async Task UpdateSettingsAsync_UpsertsBudgetAndUpdatesIsPrivate_ThenClearsBudget()
        {
            var user = new AppUser { Id = "user-1", IsActive = true, IsPrivate = false };
            UserSettings? storedSettings = null;

            _currentUserMock.Setup(x => x.UserId).Returns("user-1");
            _identityMock.Setup(x => x.FindByIdAsync("user-1")).ReturnsAsync(user);
            _identityMock.Setup(x => x.UpdateProfileAsync(It.IsAny<AppUser>()))
                .ReturnsAsync(IdentityOperationResult.Success());
            _userSettingsRepoMock.Setup(x => x.GetByUserIdAsync("user-1", default))
                .ReturnsAsync(() => storedSettings);
            _userSettingsRepoMock.Setup(x => x.AddAsync(It.IsAny<UserSettings>(), default))
                .Callback<UserSettings, CancellationToken>((s, _) => storedSettings = s)
                .Returns(Task.CompletedTask);

            var sut = CreateUserSut();

            // 1. Create budget + toggle IsPrivate = true
            var createRes = await sut.UpdateSettingsAsync(new UpdateUserSettingsRequest
            {
                IsPrivate = true,
                MonthlyExpenseBudget = 5000000m
            });

            Assert.True(createRes.IsSuccess);
            var createdVm = Assert.IsType<UserSettingsVModel>(createRes.Data);
            Assert.True(createdVm.IsPrivate);
            Assert.Equal(5000000m, createdVm.MonthlyExpenseBudget);
            Assert.NotNull(storedSettings);
            _identityMock.Verify(x => x.UpdateProfileAsync(It.Is<AppUser>(u => u.IsPrivate)), Times.Once);

            // 2. Clear budget while keeping IsPrivate untouched
            var clearRes = await sut.UpdateSettingsAsync(new UpdateUserSettingsRequest
            {
                ClearMonthlyExpenseBudget = true
            });

            Assert.True(clearRes.IsSuccess);
            var clearedVm = Assert.IsType<UserSettingsVModel>(clearRes.Data);
            Assert.True(clearedVm.IsPrivate);
            Assert.Null(clearedVm.MonthlyExpenseBudget);
        }

        [Fact]
        public async Task SearchUsersAsync_PassesBlockedExclusionsAndFriendIdsForIsPrivateEnforcement()
        {
            _currentUserMock.Setup(x => x.UserId).Returns("viewer-1");
            _relationshipRepoMock.Setup(x => x.GetBlockedUserIdsAsync("viewer-1"))
                .ReturnsAsync(new List<string> { "blocked-1" });
            _relationshipRepoMock.Setup(x => x.GetFollowingIdsAsync("viewer-1"))
                .ReturnsAsync(new HashSet<string>());
            _relationshipRepoMock.Setup(x => x.GetFriendIdsAsync("viewer-1"))
                .ReturnsAsync(new List<string> { "friend-private-1" });
            _relationshipRepoMock.Setup(x => x.GetSentFriendRequestIdsAsync("viewer-1"))
                .ReturnsAsync(new HashSet<string>());

            IReadOnlyCollection<string>? capturedExcludes = null;
            IReadOnlyCollection<string>? capturedFriends = null;

            _userQueryRepoMock.Setup(x => x.SearchUsersAsync(
                    It.IsAny<UserSearchFilterVModel>(),
                    It.IsAny<IReadOnlyCollection<string>?>(),
                    It.IsAny<IReadOnlyCollection<string>?>()))
                .Callback<UserSearchFilterVModel, IReadOnlyCollection<string>?, IReadOnlyCollection<string>?>(
                    (_, ex, fr) =>
                    {
                        capturedExcludes = ex;
                        capturedFriends = fr;
                    })
                .ReturnsAsync((1L, new List<AppUser>
                {
                    new() { Id = "friend-private-1", UserName = "minhanh", IsPrivate = true, IsActive = true }
                }));

            var sut = CreateUserSut();
            var result = await sut.SearchUsersAsync(new UserSearchFilterVModel { Keyword = "minh" });

            Assert.NotNull(capturedExcludes);
            Assert.Contains("viewer-1", capturedExcludes!);
            Assert.Contains("blocked-1", capturedExcludes!);
            Assert.NotNull(capturedFriends);
            Assert.Contains("friend-private-1", capturedFriends!);
            var item = Assert.Single(result.Records);
            Assert.True(item.IsFriend);
        }

        [Fact]
        public async Task GetBlockedUsersAsync_ReturnsPaginatedBlockedSummariesForCurrentUser()
        {
            _currentUserMock.Setup(x => x.UserId).Returns("user-1");
            _relationshipRepoMock.Setup(x => x.GetBlockedUsersAsync("user-1", It.IsAny<RelationshipFilterVModel>()))
                .ReturnsAsync((1L, new List<AppUser>
                {
                    new() { Id = "blocked-9", UserName = "spamuser", FirstName = "Spam", LastName = "Account", IsActive = true }
                }));

            var sut = CreateRelationshipSut();
            var result = await sut.GetBlockedUsersAsync(new RelationshipFilterVModel { PageNumber = 1, PageSize = 20 });

            Assert.Equal(1, result.TotalRecords);
            var blocked = Assert.Single(result.Records);
            Assert.Equal("blocked-9", blocked.Id);
            Assert.Equal("spamuser", blocked.UserName);
        }
    }
}
