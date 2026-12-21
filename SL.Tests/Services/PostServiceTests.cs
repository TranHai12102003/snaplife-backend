using Moq;
using SL.Domain.Entities;
using SL.Domain.Enums;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.VModels.Post;
using SL.Services.Services;
using Xunit;

namespace SL.Tests.Services
{
    public class PostServiceTests
    {
        private readonly Mock<IPostRepository> _postRepoMock = new();
        private readonly Mock<IFileRepository> _fileRepoMock = new();
        private readonly Mock<IRelationshipRepository> _relationshipRepoMock = new();
        private readonly Mock<IIdentityService> _identityMock = new();
        private readonly Mock<IUnitOfWork> _uowMock = new();
        private readonly Mock<ICurrentUserService> _currentUserMock = new();

        private PostService CreateSut() => new(
            _postRepoMock.Object,
            _fileRepoMock.Object,
            _relationshipRepoMock.Object,
            _identityMock.Object,
            _uowMock.Object,
            _currentUserMock.Object);

        [Fact]
        public async Task GetFriendsFeedAsync_HidesAmountForFriendWhenShowAmountIsFalse_AndIncludesCategoryName()
        {
            const string viewerId = "viewer-1";
            const string friendId = "friend-2";

            _currentUserMock.Setup(x => x.UserId).Returns(viewerId);
            _relationshipRepoMock.Setup(x => x.GetFriendIdsAsync(viewerId)).ReturnsAsync(new List<string> { friendId });
            _relationshipRepoMock.Setup(x => x.GetBlockedUserIdsAsync(viewerId)).ReturnsAsync(new List<string>());

            var post = new Post
            {
                Id = 101,
                UserId = friendId,
                Content = "Bữa trưa ngon #lunch",
                Privacy = PrivacyLevel.Friends,
                IsExpense = true,
                Amount = 65000,
                FoodName = "Bún chả",
                ExpenseCategoryId = 2,
                ExpenseCategory = new ExpenseCategory { Id = 2, Name = "Ăn trưa" },
                ShowAmountToFriends = false,
                IsActive = true
            };

            _postRepoMock.Setup(x => x.GetFriendsFeedAsync(
                    viewerId,
                    It.IsAny<IReadOnlyCollection<string>>(),
                    It.IsAny<IReadOnlyCollection<string>>(),
                    It.IsAny<PostFilterVModel>()))
                .ReturnsAsync((1L, new List<Post> { post }));

            _identityMock.Setup(x => x.FindByIdsAsync(It.IsAny<IEnumerable<string>>()))
                .ReturnsAsync(new Dictionary<string, AppUser>
                {
                    [friendId] = new AppUser { Id = friendId, UserName = "minh", FirstName = "Minh", LastName = "Nguyen" }
                });

            _postRepoMock.Setup(x => x.GetReactionSummariesForPostsAsync(
                    It.IsAny<IReadOnlyCollection<long>>(), viewerId))
                .ReturnsAsync(new Dictionary<long, PostReactionSummary>
                {
                    [101] = new PostReactionSummary(ReactionType.Love, new List<ReactionType> { ReactionType.Love, ReactionType.Like })
                });

            var sut = CreateSut();
            var result = await sut.GetFriendsFeedAsync(new PostFilterVModel());

            Assert.Equal(1, result.TotalRecords);
            var item = Assert.Single(result.Records);
            Assert.Null(item.Amount); // Hidden for friend
            Assert.Equal("Ăn trưa", item.ExpenseCategoryName);
            Assert.Equal(ReactionType.Love, item.UserReaction);
            Assert.Equal(0, item.LikeCount); // Hidden from non-owner (Locket privacy)
            Assert.Empty(item.TopReactions); // Hidden from non-owner (Locket privacy)
        }

        [Fact]
        public async Task DeletePostAsync_WhenNotOwner_ReturnsUnauthorizedError()
        {
            _currentUserMock.Setup(x => x.UserId).Returns("intruder");
            _postRepoMock.Setup(x => x.GetActiveByIdAsync(10, false))
                .ReturnsAsync(new Post { Id = 10, UserId = "owner", IsActive = true });

            var sut = CreateSut();
            var result = await sut.DeletePostAsync(10);

            Assert.False(result.IsSuccess);
            Assert.Contains("not authorized", result.Message, StringComparison.OrdinalIgnoreCase);
            _uowMock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }
    }
}
