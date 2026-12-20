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
            _relationshipRepoMock.Object,
            _notificationRepoMock.Object,
            _identityMock.Object,
            _uowMock.Object,
            _currentUserMock.Object,
            _notifierMock.Object);

        [Fact]
        public async Task ReactToPostAsync_AddReaction_BroadcastsToAuthorFriendsExcludingBlocked()
        {
            const string actorId = "friend-1";
            const string authorId = "author-1";
            const string mutualFriendId = "friend-2";
            const string blockedFriendId = "blocked-3";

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
            _relationshipRepoMock.Setup(x => x.GetFriendIdsAsync(authorId))
                .ReturnsAsync(new List<string> { actorId, mutualFriendId, blockedFriendId });
            _relationshipRepoMock.Setup(x => x.GetBlockedUserIdsAsync(authorId))
                .ReturnsAsync(new List<string> { blockedFriendId });
            _relationshipRepoMock.Setup(x => x.GetBlockedUserIdsAsync(actorId))
                .ReturnsAsync(new List<string>());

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
            Assert.Equal(1, res.TotalReactions);

            _notifierMock.Verify(x => x.NotifyPostReactionUpdatedAsync(
                It.Is<IReadOnlyCollection<string>>(ids =>
                    ids.Contains(authorId) &&
                    ids.Contains(actorId) &&
                    ids.Contains(mutualFriendId) &&
                    !ids.Contains(blockedFriendId)),
                It.Is<PostReactionUpdatedEvent>(e =>
                    e.PostId == 10 &&
                    e.PostAuthorId == authorId &&
                    e.ActorId == actorId &&
                    e.IsReacted &&
                    e.CurrentReaction == ReactionType.Haha &&
                    e.TotalReactions == 1),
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
            _relationshipRepoMock.Setup(x => x.GetFriendIdsAsync(authorId)).ReturnsAsync(new List<string> { actorId });
            _relationshipRepoMock.Setup(x => x.GetBlockedUserIdsAsync(It.IsAny<string>())).ReturnsAsync(new List<string>());
            _reactionRepoMock.Setup(x => x.GetUserReactionAsync(actorId, ReactionTargetType.Post, 10))
                .ReturnsAsync(existing);

            // 1) Update Like -> Fire
            _reactionRepoMock.Setup(x => x.GetTopReactionTypesAsync(10, 3))
                .ReturnsAsync(new List<ReactionType> { ReactionType.Wow });

            var sut = CreateSut();
            var updateRes = await sut.ReactToPostAsync(10, new ReactionRequest { Type = ReactionType.Wow });
            Assert.True(updateRes.IsSuccess);
            Assert.Equal(ReactionType.Wow, updateRes.CurrentReaction);
            Assert.Equal(1, updateRes.TotalReactions);

            // 2) Remove Fire (toggle same type)
            _reactionRepoMock.Setup(x => x.GetTopReactionTypesAsync(10, 3))
                .ReturnsAsync(new List<ReactionType>());

            var removeRes = await sut.ReactToPostAsync(10, new ReactionRequest { Type = ReactionType.Wow });
            Assert.True(removeRes.IsSuccess);
            Assert.False(removeRes.IsReacted);
            Assert.Equal(0, removeRes.TotalReactions);

            _notifierMock.Verify(x => x.NotifyPostReactionUpdatedAsync(
                It.IsAny<IReadOnlyCollection<string>>(),
                It.Is<PostReactionUpdatedEvent>(e => e.IsReacted && e.CurrentReaction == ReactionType.Wow && e.TotalReactions == 1),
                It.IsAny<CancellationToken>()), Times.Once);

            _notifierMock.Verify(x => x.NotifyPostReactionUpdatedAsync(
                It.IsAny<IReadOnlyCollection<string>>(),
                It.Is<PostReactionUpdatedEvent>(e => !e.IsReacted && e.CurrentReaction == null && e.TotalReactions == 0),
                It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task ReactToPostAsync_PrivatePost_OnlyBroadcastsToOwner()
        {
            const string ownerId = "owner-1";

            _currentUserMock.Setup(x => x.UserId).Returns(ownerId);
            _postRepoMock.Setup(x => x.GetByIdAsync(20))
                .ReturnsAsync(new Post
                {
                    Id = 20,
                    UserId = ownerId,
                    Privacy = PrivacyLevel.Private,
                    LikeCount = 0,
                    IsActive = true
                });

            _reactionRepoMock.Setup(x => x.GetUserReactionAsync(ownerId, ReactionTargetType.Post, 20))
                .ReturnsAsync((Reaction?)null);
            _reactionRepoMock.Setup(x => x.GetTopReactionTypesAsync(20, 3))
                .ReturnsAsync(new List<ReactionType> { ReactionType.Love });

            var sut = CreateSut();
            var res = await sut.ReactToPostAsync(20, new ReactionRequest { Type = ReactionType.Love });

            Assert.True(res.IsSuccess);
            _relationshipRepoMock.Verify(x => x.GetFriendIdsAsync(It.IsAny<string>()), Times.Never);
            _notifierMock.Verify(x => x.NotifyPostReactionUpdatedAsync(
                It.Is<IReadOnlyCollection<string>>(ids => ids.Count == 1 && ids.Contains(ownerId)),
                It.Is<PostReactionUpdatedEvent>(e => e.PostId == 20 && e.TotalReactions == 1),
                It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}
