using Moq;
using SL.Domain.Entities;
using SL.Domain.Enums;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.VModels.Reaction;
using SL.Services.Services;
using Xunit;

namespace SL.Tests.Services
{
    public class ReactionServiceTests
    {
        private readonly Mock<IPostRepository> _postRepoMock = new();
        private readonly Mock<IReactionRepository> _reactionRepoMock = new();
        private readonly Mock<IRelationshipRepository> _relationshipRepoMock = new();
        private readonly Mock<INotificationRepository> _notificationRepoMock = new();
        private readonly Mock<IIdentityService> _identityMock = new();
        private readonly Mock<IUnitOfWork> _uowMock = new();
        private readonly Mock<ICurrentUserService> _currentUserMock = new();
        private readonly Mock<IReactionRealtimeNotifier> _notifierMock = new();

        private ReactionService CreateSut() => new(
            _postRepoMock.Object,
            _reactionRepoMock.Object,
            new PostVisibilityService(_relationshipRepoMock.Object, _postRepoMock.Object),
            _notificationRepoMock.Object,
            _identityMock.Object,
            _uowMock.Object,
            _currentUserMock.Object,
            _notifierMock.Object);

        [Fact]
        public async Task ReactToPostAsync_WhenOwnerReactsToOwnPost_IsRejected()
        {
            const string ownerId = "owner-1";

            _currentUserMock.Setup(x => x.UserId).Returns(ownerId);
            _postRepoMock.Setup(x => x.GetByIdAsync(20))
                .ReturnsAsync(new Post
                {
                    Id = 20,
                    UserId = ownerId,
                    Privacy = PrivacyLevel.Friends,
                    LikeCount = 0,
                    IsActive = true
                });

            var sut = CreateSut();
            var res = await sut.ReactToPostAsync(20, new ReactionRequest { Type = ReactionType.Love });

            Assert.False(res.IsSuccess);
            _reactionRepoMock.Verify(x => x.AddAsync(It.IsAny<Reaction>()), Times.Never);
            _notifierMock.Verify(x => x.NotifyPostReactionUpdatedAsync(
                It.IsAny<IReadOnlyCollection<string>>(),
                It.IsAny<PostReactionUpdatedEvent>(),
                It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task ReactToPostAsync_AddReaction_BroadcastsOnlyToAuthorAndActor()
        {
            const string actorId = "friend-1";
            const string authorId = "author-1";

            _currentUserMock.Setup(x => x.UserId).Returns(actorId);
            _postRepoMock.Setup(x => x.GetByIdAsync(10))
                .ReturnsAsync(new Post
                {
                    Id = 10,
                    UserId = authorId,
                    Privacy = PrivacyLevel.Friends,
                    LikeCount = 0,
                    IsActive = true
                });

            _relationshipRepoMock.Setup(x => x.IsBlockedAsync(actorId, authorId)).ReturnsAsync(false);
            _relationshipRepoMock.Setup(x => x.IsFriendAsync(actorId, authorId)).ReturnsAsync(true);

            _reactionRepoMock.Setup(x => x.GetUserReactionAsync(actorId, ReactionTargetType.Post, 10))
                .ReturnsAsync((Reaction?)null);
            _reactionRepoMock.Setup(x => x.GetTopReactionTypesAsync(10, 3))
                .ReturnsAsync(new List<ReactionType> { ReactionType.Haha });

            _identityMock.Setup(x => x.FindByIdAsync(actorId))
                .ReturnsAsync(new AppUser { Id = actorId, FirstName = "Minh" });

            var sut = CreateSut();
            var res = await sut.ReactToPostAsync(10, new ReactionRequest { Type = ReactionType.Haha });

            Assert.True(res.IsSuccess);
            Assert.True(res.IsReacted);
            // Locket privacy: HTTP response hides aggregate counts & top emojis from non-owner actor
            Assert.Equal(0, res.TotalReactions);
            Assert.Empty(res.TopReactions);
            Assert.Empty(res.TopReactionEmojis);

            // SignalR broadcasts split payloads: owner receives full count (1), actor receives zeroed aggregates (0)
            _notifierMock.Verify(x => x.NotifyPostReactionUpdatedAsync(
                It.Is<IReadOnlyCollection<string>>(ids => ids.Count == 1 && ids.Contains(authorId)),
                It.Is<PostReactionUpdatedEvent>(e =>
                    e.PostId == 10 &&
                    e.PostAuthorId == authorId &&
                    e.ActorId == actorId &&
                    e.IsReacted &&
                    e.CurrentReaction == ReactionType.Haha &&
                    e.TotalReactions == 1),
                It.IsAny<CancellationToken>()), Times.Once);

            _notifierMock.Verify(x => x.NotifyPostReactionUpdatedAsync(
                It.Is<IReadOnlyCollection<string>>(ids => ids.Count == 1 && ids.Contains(actorId)),
                It.Is<PostReactionUpdatedEvent>(e =>
                    e.PostId == 10 &&
                    e.ActorId == actorId &&
                    e.IsReacted &&
                    e.CurrentReaction == ReactionType.Haha &&
                    e.TotalReactions == 0 &&
                    e.TopReactions.Count == 0 &&
                    e.TopReactionEmojis.Count == 0),
                It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task ReactToPostAsync_UpdateAndRemoveReaction_BroadcastsUpdatedCounts()
        {
            const string actorId = "friend-1";
            const string authorId = "author-1";

            _currentUserMock.Setup(x => x.UserId).Returns(actorId);
            var post = new Post
            {
                Id = 10,
                UserId = authorId,
                Privacy = PrivacyLevel.Friends,
                LikeCount = 1,
                IsActive = true
            };
            var existing = new Reaction
            {
                Id = 50,
                UserId = actorId,
                TargetType = ReactionTargetType.Post,
                TargetId = 10,
                Type = ReactionType.Like,
                IsActive = true
            };

            _postRepoMock.Setup(x => x.GetByIdAsync(10)).ReturnsAsync(post);
            _relationshipRepoMock.Setup(x => x.IsBlockedAsync(actorId, authorId)).ReturnsAsync(false);
            _relationshipRepoMock.Setup(x => x.IsFriendAsync(actorId, authorId)).ReturnsAsync(true);
            _reactionRepoMock.Setup(x => x.GetUserReactionAsync(actorId, ReactionTargetType.Post, 10))
                .ReturnsAsync(existing);

            // 1) Update Like -> Wow
            _reactionRepoMock.Setup(x => x.GetTopReactionTypesAsync(10, 3))
                .ReturnsAsync(new List<ReactionType> { ReactionType.Wow });

            var sut = CreateSut();
            var updateRes = await sut.ReactToPostAsync(10, new ReactionRequest { Type = ReactionType.Wow });
            Assert.True(updateRes.IsSuccess);
            Assert.Equal(ReactionType.Wow, updateRes.CurrentReaction);
            Assert.Equal(0, updateRes.TotalReactions);
            Assert.Equal(1, post.LikeCount);

            // 2) Remove Wow (toggle same type)
            _reactionRepoMock.Setup(x => x.GetTopReactionTypesAsync(10, 3))
                .ReturnsAsync(new List<ReactionType>());

            var removeRes = await sut.ReactToPostAsync(10, new ReactionRequest { Type = ReactionType.Wow });
            Assert.True(removeRes.IsSuccess);
            Assert.False(removeRes.IsReacted);
            Assert.Equal(0, removeRes.TotalReactions);
            Assert.Equal(0, post.LikeCount);

            _notifierMock.Verify(x => x.NotifyPostReactionUpdatedAsync(
                It.Is<IReadOnlyCollection<string>>(ids => ids.Count == 1 && ids.Contains(authorId)),
                It.Is<PostReactionUpdatedEvent>(e => e.IsReacted && e.CurrentReaction == ReactionType.Wow && e.TotalReactions == 1),
                It.IsAny<CancellationToken>()), Times.Once);

            _notifierMock.Verify(x => x.NotifyPostReactionUpdatedAsync(
                It.Is<IReadOnlyCollection<string>>(ids => ids.Count == 1 && ids.Contains(authorId)),
                It.Is<PostReactionUpdatedEvent>(e => !e.IsReacted && e.CurrentReaction == null && e.TotalReactions == 0),
                It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GetPostReactionsAsync_ReturnsEmptyForNonOwner_AndReturnsListForOwner()
        {
            const string authorId = "author-1";
            const string friendId = "friend-1";

            _postRepoMock.Setup(x => x.GetByIdAsync(10))
                .ReturnsAsync(new Post { Id = 10, UserId = authorId, Privacy = PrivacyLevel.Friends, IsActive = true });

            _reactionRepoMock.Setup(x => x.GetPostReactionsWithUsersAsync(10))
                .ReturnsAsync(new List<ReactionWithUser>
                {
                    new(new Reaction { Id = 1, UserId = friendId, Type = ReactionType.Like }, new AppUser { Id = friendId, UserName = "friend1" })
                });

            // Non-owner receives empty list
            _currentUserMock.Setup(x => x.UserId).Returns(friendId);
            var sut = CreateSut();
            var friendResult = await sut.GetPostReactionsAsync(10);
            Assert.Empty(friendResult);

            // Owner receives full reaction list
            _currentUserMock.Setup(x => x.UserId).Returns(authorId);
            var ownerResult = await sut.GetPostReactionsAsync(10);
            Assert.Single(ownerResult);
            Assert.Equal("❤️", ownerResult[0].Emoji);
        }

        [Fact]
        public async Task ReactToPostAsync_CustomEmoji_AddUpdateAndToggleOff_WorksAndRejectsPlainText()
        {
            const string actorId = "friend-1";
            const string authorId = "author-1";

            _currentUserMock.Setup(x => x.UserId).Returns(actorId);
            var post = new Post
            {
                Id = 30,
                UserId = authorId,
                Privacy = PrivacyLevel.Friends,
                LikeCount = 0,
                IsActive = true
            };

            _postRepoMock.Setup(x => x.GetByIdAsync(30)).ReturnsAsync(post);
            _relationshipRepoMock.Setup(x => x.IsBlockedAsync(actorId, authorId)).ReturnsAsync(false);
            _relationshipRepoMock.Setup(x => x.IsFriendAsync(actorId, authorId)).ReturnsAsync(true);

            var sut = CreateSut();

            // 0) Rejects arbitrary non-emoji text & plain ASCII punctuation
            var invalidRes = await sut.ReactToPostAsync(30, new ReactionRequest { Emoji = "hello" });
            Assert.False(invalidRes.IsSuccess);
            var punctuationRes = await sut.ReactToPostAsync(30, new ReactionRequest { Emoji = "!!!" });
            Assert.False(punctuationRes.IsSuccess);

            // 1) Add custom emoji 🥺
            Reaction? savedReaction = null;
            _reactionRepoMock.Setup(x => x.GetUserReactionAsync(actorId, ReactionTargetType.Post, 30))
                .ReturnsAsync(() => savedReaction);
            _reactionRepoMock.Setup(x => x.AddAsync(It.IsAny<Reaction>()))
                .Callback<Reaction>(r => savedReaction = r)
                .Returns(Task.CompletedTask);
            _reactionRepoMock.Setup(x => x.GetTopReactionTypesAsync(30, 3))
                .ReturnsAsync(new List<ReactionType> { ReactionType.Like });
            _reactionRepoMock.Setup(x => x.GetTopReactionEmojisAsync(30, 3))
                .ReturnsAsync(() => savedReaction?.Emoji != null ? new List<string> { savedReaction.Emoji } : new List<string>());

            var addRes = await sut.ReactToPostAsync(30, new ReactionRequest { Emoji = "🥺" });
            Assert.True(addRes.IsSuccess);
            Assert.True(addRes.IsReacted);
            Assert.Equal("🥺", addRes.CurrentReactionEmoji);
            Assert.Empty(addRes.TopReactionEmojis);

            // 2) Update 🥺 -> 1️⃣ (keycap emoji allowed)
            var keycapRes = await sut.ReactToPostAsync(30, new ReactionRequest { Emoji = "1\uFE0F\u20E3" });
            Assert.True(keycapRes.IsSuccess);
            Assert.Equal("1\uFE0F\u20E3", keycapRes.CurrentReactionEmoji);

            // 2b) Update 1️⃣ -> 🫶
            var updateRes = await sut.ReactToPostAsync(30, new ReactionRequest { Emoji = "🫶" });
            Assert.True(updateRes.IsSuccess);
            Assert.True(updateRes.IsReacted);
            Assert.Equal("🫶", updateRes.CurrentReactionEmoji);
            Assert.Equal(1, post.LikeCount);

            // 3) Toggle off 🫶
            _reactionRepoMock.Setup(x => x.Remove(It.IsAny<Reaction>()))
                .Callback<Reaction>(_ => savedReaction = null);
            var removeRes = await sut.ReactToPostAsync(30, new ReactionRequest { Emoji = "\U0001FAF6" });
            Assert.True(removeRes.IsSuccess);
            Assert.False(removeRes.IsReacted);
            Assert.Null(removeRes.CurrentReactionEmoji);
            Assert.Equal(0, post.LikeCount);

            // 4) Bare heart (\u2764) canonicalizes to \u2764\uFE0F and toggles off cleanly with \u2764\uFE0F
            var addBareHeart = await sut.ReactToPostAsync(30, new ReactionRequest { Emoji = "\u2764" });
            Assert.True(addBareHeart.IsSuccess);
            Assert.True(addBareHeart.IsReacted);
            Assert.Equal("\u2764\uFE0F", addBareHeart.CurrentReactionEmoji);

            var toggleFullHeart = await sut.ReactToPostAsync(30, new ReactionRequest { Emoji = "\u2764\uFE0F" });
            Assert.True(toggleFullHeart.IsSuccess);
            Assert.False(toggleFullHeart.IsReacted);
            Assert.Equal(0, post.LikeCount);
        }
    }
}
