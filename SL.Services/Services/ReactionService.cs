using SL.Domain.Common.Constants;
using SL.Domain.Common.Helpers;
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

            if (post.UserId == currentUserId)
            {
                return new ReactionActionResponse
                {
                    IsSuccess = false,
                    Message = "Bạn không thể tự thả biểu cảm vào bài Snap của chính mình."
                };
            }

            if (!await CanViewPostAsync(post, currentUserId))
            {
                return new ReactionActionResponse { IsSuccess = false, Message = "You are not authorized to react to this Snap." };
            }

            string targetEmoji;
            ReactionType targetType;
            if (!string.IsNullOrWhiteSpace(request.Emoji))
            {
                if (!ReactionEmojiHelper.TryNormalizeEmoji(request.Emoji, out targetEmoji))
                {
                    return new ReactionActionResponse
                    {
                        IsSuccess = false,
                        Message = "Biểu cảm không hợp lệ."
                    };
                }
                targetType = ReactionEmojiHelper.InferReactionType(targetEmoji, request.Type);
            }
            else
            {
                targetType = Enum.IsDefined(typeof(ReactionType), request.Type)
                    ? request.Type
                    : ReactionType.Like;
                targetEmoji = ReactionEmojiHelper.ToDefaultEmoji(targetType);
            }

            var existingReaction = await _reactionRepository.GetUserReactionAsync(currentUserId, ReactionTargetType.Post, postId);

            if (existingReaction != null)
            {
                var existingEmoji = ReactionEmojiHelper.ResolveEmoji(existingReaction.Type, existingReaction.Emoji);
                if (ReactionEmojiHelper.AreSameEmoji(existingEmoji, targetEmoji))
                {
                    _reactionRepository.Remove(existingReaction);
                    if (post.LikeCount > 0) post.LikeCount--;
                    await _unitOfWork.SaveChangesAsync();
                    var (topAfterRemove, topEmojisAfterRemove) = await GetTopReactionsAsync(postId);
                    await BroadcastReactionUpdateAsync(
                        post,
                        currentUserId,
                        false,
                        null,
                        null,
                        topAfterRemove,
                        topEmojisAfterRemove);

                    return new ReactionActionResponse
                    {
                        IsSuccess = true,
                        IsReacted = false,
                        CurrentReaction = null,
                        CurrentReactionEmoji = null,
                        TotalReactions = post.LikeCount,
                        TopReactions = topAfterRemove,
                        TopReactionEmojis = topEmojisAfterRemove,
                        Message = "Reaction removed."
                    };
                }
                else
                {
                    existingReaction.Type = targetType;
                    existingReaction.Emoji = targetEmoji;
                    existingReaction.UpdatedDate = DateTime.UtcNow;
                    existingReaction.UpdatedBy = currentUserId;
                    await _unitOfWork.SaveChangesAsync();
                    var (topAfterUpdate, topEmojisAfterUpdate) = await GetTopReactionsAsync(postId);
                    await BroadcastReactionUpdateAsync(
                        post,
                        currentUserId,
                        true,
                        targetType,
                        targetEmoji,
                        topAfterUpdate,
                        topEmojisAfterUpdate);

                    return new ReactionActionResponse
                    {
                        IsSuccess = true,
                        IsReacted = true,
                        CurrentReaction = targetType,
                        CurrentReactionEmoji = targetEmoji,
                        TotalReactions = post.LikeCount,
                        TopReactions = topAfterUpdate,
                        TopReactionEmojis = topEmojisAfterUpdate,
                        Message = "Reaction updated."
                    };
                }
            }

            var newReaction = new Reaction
            {
                UserId = currentUserId,
                TargetType = ReactionTargetType.Post,
                TargetId = postId,
                Type = targetType,
                Emoji = targetEmoji,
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
                    Message = $"{(string.IsNullOrWhiteSpace(currentUser?.FullName) ? "Một người bạn" : currentUser.FullName)} đã thả {targetEmoji} vào bài Snap của bạn.",
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = currentUserId
                });
            }

            await _unitOfWork.SaveChangesAsync();
            var (topAfterAdd, topEmojisAfterAdd) = await GetTopReactionsAsync(postId);
            await BroadcastReactionUpdateAsync(
                post,
                currentUserId,
                true,
                targetType,
                targetEmoji,
                topAfterAdd,
                topEmojisAfterAdd);

            return new ReactionActionResponse
            {
                IsSuccess = true,
                IsReacted = true,
                CurrentReaction = targetType,
                CurrentReactionEmoji = targetEmoji,
                TotalReactions = post.LikeCount,
                TopReactions = topAfterAdd,
                TopReactionEmojis = topEmojisAfterAdd,
                Message = "Reaction added."
            };
        }

        private async Task<(List<ReactionType> Types, List<string> Emojis)> GetTopReactionsAsync(long postId)
        {
            var types = await _reactionRepository.GetTopReactionTypesAsync(postId) ?? new List<ReactionType>();
            var emojis = await _reactionRepository.GetTopReactionEmojisAsync(postId);
            if (emojis == null || (emojis.Count == 0 && types.Count > 0))
            {
                emojis = types.Select(ReactionEmojiHelper.ToDefaultEmoji).Distinct().ToList();
            }
            return (types, emojis);
        }

        public async Task<List<ReactionItemVModel>> GetPostReactionsAsync(long postId)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new List<ReactionItemVModel>();
            }

            var post = await _postRepository.GetByIdAsync(postId);
            if (post == null || post.IsActive != true)
            {
                return new List<ReactionItemVModel>();
            }

            // Locket-style strict privacy: only the post owner can view who reacted
            if (post.UserId != currentUserId)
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

            if (post.Privacy == PrivacyLevel.SpecificFriends)
            {
                return await _relationshipRepository.IsFriendAsync(viewerId, post.UserId)
                    && await _postRepository.IsPostRecipientAsync(post.Id, viewerId);
            }

            return true;
        }

        private async Task BroadcastReactionUpdateAsync(
            Post post,
            string actorId,
            bool isReacted,
            ReactionType? currentReaction,
            string? currentReactionEmoji,
            List<ReactionType> topReactions,
            List<string> topReactionEmojis)
        {
            try
            {
                // Locket-style strict privacy: only notify post owner (for live Activity Pill)
                // and the actor (for multi-device UserReaction sync).
                var targetIds = new HashSet<string>(StringComparer.Ordinal)
                {
                    post.UserId,
                    actorId
                };

                await _realtimeNotifier.NotifyPostReactionUpdatedAsync(
                    targetIds,
                    new PostReactionUpdatedEvent
                    {
                        PostId = post.Id,
                        PostAuthorId = post.UserId,
                        ActorId = actorId,
                        IsReacted = isReacted,
                        CurrentReaction = currentReaction,
                        CurrentReactionEmoji = currentReactionEmoji,
                        TotalReactions = post.LikeCount,
                        TopReactions = topReactions,
                        TopReactionEmojis = topReactionEmojis,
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
