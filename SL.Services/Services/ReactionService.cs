using SL.Domain.Common.Constants;
using SL.Domain.Entities;
using SL.Domain.Enums;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices;
using SL.Domain.VModels.Reaction;
using SL.Services.Mappings;

namespace SL.Services.Services
{
    public class ReactionService : IReactionService
    {
        private readonly IPostRepository _postRepository;
        private readonly IReactionRepository _reactionRepository;
        private readonly IRelationshipRepository _relationshipRepository;
        private readonly INotificationRepository _notificationRepository;
        private readonly IIdentityService _identityService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IReactionRealtimeNotifier _realtimeNotifier;

        public ReactionService(
            IPostRepository postRepository,
            IReactionRepository reactionRepository,
            IRelationshipRepository relationshipRepository,
            INotificationRepository notificationRepository,
            IIdentityService identityService,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IReactionRealtimeNotifier realtimeNotifier)
        {
            _postRepository = postRepository;
            _reactionRepository = reactionRepository;
            _relationshipRepository = relationshipRepository;
            _notificationRepository = notificationRepository;
            _identityService = identityService;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _realtimeNotifier = realtimeNotifier;
        }

        public async Task<ReactionActionResponse> ReactToPostAsync(long postId, ReactionRequest request)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ReactionActionResponse { IsSuccess = false, Message = Strings.Messages.UserNotAuthenticated };
            }

            var post = await _postRepository.GetByIdAsync(postId);
            if (post == null || post.IsActive != true)
            {
                return new ReactionActionResponse { IsSuccess = false, Message = "Snap not found." };
            }

            if (!await CanViewPostAsync(post, currentUserId))
            {
                return new ReactionActionResponse { IsSuccess = false, Message = "You are not authorized to react to this Snap." };
            }

            var existingReaction = await _reactionRepository.GetUserReactionAsync(currentUserId, ReactionTargetType.Post, postId);

            if (existingReaction != null)
            {
                if (existingReaction.Type == request.Type)
                {
                    _reactionRepository.Remove(existingReaction);
                    if (post.LikeCount > 0) post.LikeCount--;
                    await _unitOfWork.SaveChangesAsync();
                    var topAfterRemove = await _reactionRepository.GetTopReactionTypesAsync(postId);
                    await BroadcastReactionUpdateAsync(post, currentUserId, false, null, topAfterRemove);

                    return new ReactionActionResponse
                    {
                        IsSuccess = true,
                        IsReacted = false,
                        CurrentReaction = null,
                        TotalReactions = post.LikeCount,
                        TopReactions = topAfterRemove,
                        Message = "Reaction removed."
                    };
                }
                else
                {
                    existingReaction.Type = request.Type;
                    existingReaction.UpdatedDate = DateTime.UtcNow;
                    existingReaction.UpdatedBy = currentUserId;
                    await _unitOfWork.SaveChangesAsync();
                    var topAfterUpdate = await _reactionRepository.GetTopReactionTypesAsync(postId);
                    await BroadcastReactionUpdateAsync(post, currentUserId, true, request.Type, topAfterUpdate);

                    return new ReactionActionResponse
                    {
                        IsSuccess = true,
                        IsReacted = true,
                        CurrentReaction = request.Type,
                        TotalReactions = post.LikeCount,
                        TopReactions = topAfterUpdate,
                        Message = "Reaction updated."
                    };
                }
            }

            var newReaction = new Reaction
            {
                UserId = currentUserId,
                TargetType = ReactionTargetType.Post,
                TargetId = postId,
                Type = request.Type,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUserId,
                IsActive = true
            };

            await _reactionRepository.AddAsync(newReaction);
            post.LikeCount++;

            if (post.UserId != currentUserId)
            {
                var currentUser = await _identityService.FindByIdAsync(currentUserId);
                await _notificationRepository.AddAsync(new Notification
                {
                    ReceiverId = post.UserId,
                    ActorId = currentUserId,
                    Type = NotificationType.LikedPost,
                    EntityId = postId,
                    Message = $"{(string.IsNullOrWhiteSpace(currentUser?.FullName) ? "A friend" : currentUser.FullName)} reacted {request.Type} to your Snap.",
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = currentUserId
                });
            }

            await _unitOfWork.SaveChangesAsync();
            var topAfterAdd = await _reactionRepository.GetTopReactionTypesAsync(postId);
            await BroadcastReactionUpdateAsync(post, currentUserId, true, request.Type, topAfterAdd);

            return new ReactionActionResponse
            {
                IsSuccess = true,
                IsReacted = true,
                CurrentReaction = request.Type,
                TotalReactions = post.LikeCount,
                TopReactions = topAfterAdd,
                Message = "Reaction added."
            };
        }

        public async Task<List<ReactionItemVModel>> GetPostReactionsAsync(long postId)
        {
            var post = await _postRepository.GetByIdAsync(postId);
            if (post == null || post.IsActive != true)
            {
                return new List<ReactionItemVModel>();
            }

            if (!await CanViewPostAsync(post, _currentUser.UserId))
            {
                return new List<ReactionItemVModel>();
            }

            var reactions = await _reactionRepository.GetPostReactionsWithUsersAsync(postId);
            return reactions.Select(r => ReactionMappings.EntityToItemVModel(r.Reaction, r.User)).ToList();
        }

        private async Task<bool> CanViewPostAsync(Post post, string? viewerId)
        {
            if (!string.IsNullOrEmpty(viewerId) && viewerId == post.UserId)
            {
                return true;
            }

            if (string.IsNullOrEmpty(viewerId))
            {
                return post.Privacy == PrivacyLevel.Public && post.GroupId == null;
            }

            if (await _relationshipRepository.IsBlockedAsync(viewerId, post.UserId))
            {
                return false;
            }

            if (post.Privacy == PrivacyLevel.Private)
            {
                return false;
            }

            if (post.Privacy == PrivacyLevel.Friends)
            {
                return await _relationshipRepository.IsFriendAsync(viewerId, post.UserId);
            }

            return true;
        }

        private async Task BroadcastReactionUpdateAsync(
            Post post,
            string actorId,
            bool isReacted,
            ReactionType? currentReaction,
            List<ReactionType> topReactions)
        {
            try
            {
                var targetIds = new HashSet<string>(StringComparer.Ordinal)
                {
                    post.UserId,
                    actorId
                };

                if (post.Privacy != PrivacyLevel.Private && post.GroupId == null)
                {
                    var authorFriendIds = await _relationshipRepository.GetFriendIdsAsync(post.UserId);
                    var authorBlockedIds = new HashSet<string>(
                        await _relationshipRepository.GetBlockedUserIdsAsync(post.UserId),
                        StringComparer.Ordinal);
                    var actorBlockedIds = string.Equals(actorId, post.UserId, StringComparison.Ordinal)
                        ? authorBlockedIds
                        : new HashSet<string>(
                            await _relationshipRepository.GetBlockedUserIdsAsync(actorId),
                            StringComparer.Ordinal);

                    foreach (var friendId in authorFriendIds)
                    {
                        if (!authorBlockedIds.Contains(friendId) && !actorBlockedIds.Contains(friendId))
                        {
                            targetIds.Add(friendId);
                        }
                    }
                }

                await _realtimeNotifier.NotifyPostReactionUpdatedAsync(
                    targetIds,
                    new PostReactionUpdatedEvent
                    {
                        PostId = post.Id,
                        PostAuthorId = post.UserId,
                        ActorId = actorId,
                        IsReacted = isReacted,
                        CurrentReaction = currentReaction,
                        TotalReactions = post.LikeCount,
                        TopReactions = topReactions,
                        UpdatedAtUtc = DateTime.UtcNow
                    });
            }
            catch
            {
                // Real-time broadcast failure must never fail an already committed reaction update
            }
        }
    }
}
