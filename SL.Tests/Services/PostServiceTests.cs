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
        private readonly Mock<IExpenseRepository> _expenseRepoMock = new();
        private readonly Mock<IIdentityService> _identityMock = new();
        private readonly Mock<IUnitOfWork> _uowMock = new();
        private readonly Mock<ICurrentUserService> _currentUserMock = new();

        private PostService CreateSut() => new(
            _postRepoMock.Object,
            _fileRepoMock.Object,
            _relationshipRepoMock.Object,
            _expenseRepoMock.Object,
            new PostVisibilityService(_relationshipRepoMock.Object, _postRepoMock.Object),
            _identityMock.Object,
            _uowMock.Object,
            _currentUserMock.Object);

        [Fact]
        public async Task GetFriendsFeedAsync_AlwaysHidesAllExpenseDetailsForFriend_EvenWhenLegacyShowAmountIsTrue()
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
                LocationName = "Lò Đúc, Hai Bà Trưng, Hà Nội",
                Latitude = 21.0152,
                Longitude = 105.8568,
                Privacy = PrivacyLevel.Friends,
                IsExpense = true,
                Amount = 65000,
                FoodName = "Bún chả",
                ExpenseCategoryId = 2,
                ExpenseCategory = new ExpenseCategory { Id = 2, Name = "Ăn trưa" },
                ShowAmountToFriends = true,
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
            Assert.False(item.IsExpense);
            Assert.Null(item.Amount);
            Assert.Null(item.FoodName);
            Assert.Null(item.ExpenseCategoryId);
            Assert.Null(item.ExpenseCategoryName);
            Assert.False(item.ShowAmountToFriends);
            Assert.Equal(21.0152, item.Latitude); // Shared for Snap Map
            Assert.Equal(105.8568, item.Longitude);
            Assert.Equal(ReactionType.Love, item.UserReaction);
            Assert.Equal(0, item.LikeCount); // Hidden from non-owner (Locket privacy)
            Assert.Empty(item.TopReactions); // Hidden from non-owner (Locket privacy)
        }

        [Fact]
        public async Task GetFriendsFeedAsync_WhenAuthorIdFilterIsValidFriend_NarrowsQueryToThatAuthor()
        {
            const string viewerId = "viewer-1";
            const string friendA = "friend-a";
            const string friendB = "friend-b";

            _currentUserMock.Setup(x => x.UserId).Returns(viewerId);
            _relationshipRepoMock.Setup(x => x.GetFriendIdsAsync(viewerId)).ReturnsAsync(new List<string> { friendA, friendB });
            _relationshipRepoMock.Setup(x => x.GetBlockedUserIdsAsync(viewerId)).ReturnsAsync(new List<string>());

            IReadOnlyCollection<string>? capturedAuthors = null;
            _postRepoMock.Setup(x => x.GetFriendsFeedAsync(
                    viewerId,
                    It.IsAny<IReadOnlyCollection<string>>(),
                    It.IsAny<IReadOnlyCollection<string>>(),
                    It.IsAny<PostFilterVModel>()))
                .Callback<string, IReadOnlyCollection<string>, IReadOnlyCollection<string>, PostFilterVModel>((_, authors, _, _) => capturedAuthors = authors)
                .ReturnsAsync((0L, new List<Post>()));

            var sut = CreateSut();
            await sut.GetFriendsFeedAsync(new PostFilterVModel { AuthorId = friendA });

            Assert.NotNull(capturedAuthors);
            Assert.Equal(new[] { friendA }, capturedAuthors);
        }

        [Fact]
        public async Task GetFriendsFeedAsync_WhenAuthorIdFilterIsStranger_ReturnsEmptyWithoutQueryingPosts()
        {
            const string viewerId = "viewer-1";
            _currentUserMock.Setup(x => x.UserId).Returns(viewerId);
            _relationshipRepoMock.Setup(x => x.GetFriendIdsAsync(viewerId)).ReturnsAsync(new List<string> { "friend-a" });
            _relationshipRepoMock.Setup(x => x.GetBlockedUserIdsAsync(viewerId)).ReturnsAsync(new List<string>());

            var sut = CreateSut();
            var result = await sut.GetFriendsFeedAsync(new PostFilterVModel { AuthorId = "stranger-99" });

            Assert.Equal(0, result.TotalRecords);
            Assert.Empty(result.Records);
            _postRepoMock.Verify(x => x.GetFriendsFeedAsync(
                It.IsAny<string>(),
                It.IsAny<IReadOnlyCollection<string>>(),
                It.IsAny<IReadOnlyCollection<string>>(),
                It.IsAny<PostFilterVModel>()), Times.Never);
        }

        [Fact]
        public async Task DeletePostAsync_WhenNotOwner_ReturnsUnauthorizedError()
        {
            _currentUserMock.Setup(x => x.UserId).Returns("intruder");
            _postRepoMock.Setup(x => x.GetActiveByIdAsync(10, true, false))
                .ReturnsAsync(new Post { Id = 10, UserId = "owner", IsActive = true });

            var sut = CreateSut();
            var result = await sut.DeletePostAsync(10);

            Assert.False(result.IsSuccess);
            Assert.Contains("not authorized", result.Message, StringComparison.OrdinalIgnoreCase);
            _uowMock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GetPostByIdAsync_SpecificFriends_AllowsRecipientAndBlocksNonRecipient()
        {
            const string ownerId = "owner-1";
            const string allowedFriendId = "friend-allowed";
            const string excludedFriendId = "friend-excluded";

            var post = new Post
            {
                Id = 200,
                UserId = ownerId,
                Content = "Riêng cho bạn thân",
                Privacy = PrivacyLevel.SpecificFriends,
                IsActive = true,
                PostRecipients = new List<PostRecipient>
                {
                    new() { PostId = 200, UserId = allowedFriendId }
                }
            };

            _postRepoMock.Setup(x => x.GetActiveByIdWithDetailsAsync(200)).ReturnsAsync(post);
            _relationshipRepoMock.Setup(x => x.IsBlockedAsync(It.IsAny<string>(), ownerId)).ReturnsAsync(false);
            _relationshipRepoMock.Setup(x => x.IsFriendAsync(allowedFriendId, ownerId)).ReturnsAsync(true);
            _relationshipRepoMock.Setup(x => x.IsFriendAsync(excludedFriendId, ownerId)).ReturnsAsync(true);
            _identityMock.Setup(x => x.FindByIdsAsync(It.IsAny<IEnumerable<string>>()))
                .ReturnsAsync(new Dictionary<string, AppUser>
                {
                    [ownerId] = new AppUser { Id = ownerId, UserName = "owner" }
                });
            _postRepoMock.Setup(x => x.GetReactionSummariesForPostsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<string?>()))
                .ReturnsAsync(new Dictionary<long, PostReactionSummary>());

            var sut = CreateSut();

            // Excluded friend cannot view
            _currentUserMock.Setup(x => x.UserId).Returns(excludedFriendId);
            var excludedView = await sut.GetPostByIdAsync(200);
            Assert.Null(excludedView);

            // Included friend can view, but does NOT receive RecipientUserIds list
            _currentUserMock.Setup(x => x.UserId).Returns(allowedFriendId);
            var allowedView = await sut.GetPostByIdAsync(200);
            Assert.NotNull(allowedView);
            Assert.Null(allowedView!.RecipientUserIds);

            // Owner sees RecipientUserIds
            _currentUserMock.Setup(x => x.UserId).Returns(ownerId);
            var ownerView = await sut.GetPostByIdAsync(200);
            Assert.NotNull(ownerView);
            Assert.Equal(new[] { allowedFriendId }, ownerView!.RecipientUserIds);
        }

        [Fact]
        public async Task CreatePostAsync_RejectsNegativeAmount_AndForeignExpenseCategory()
        {
            const string userId = "user-1";
            _currentUserMock.Setup(x => x.UserId).Returns(userId);
            _identityMock.Setup(x => x.FindByIdAsync(userId))
                .ReturnsAsync(new AppUser { Id = userId, IsActive = true });

            var sut = CreateSut();

            var negRes = await sut.CreatePostAsync(new PostCreateRequest
            {
                IsExpense = true,
                Amount = -5000
            });
            Assert.False(negRes.IsSuccess);

            _expenseRepoMock.Setup(x => x.GetCategoryByIdAsync(99))
                .ReturnsAsync(new ExpenseCategory { Id = 99, UserId = "other-user", IsDefault = false, IsActive = true });

            var foreignCatRes = await sut.CreatePostAsync(new PostCreateRequest
            {
                IsExpense = true,
                Amount = 25000,
                ExpenseCategoryId = 99
            });
            Assert.False(foreignCatRes.IsSuccess);
        }
    }
}
