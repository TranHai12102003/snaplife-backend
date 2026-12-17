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
        private readonly INotificationRepository _notificationRepository;
        private readonly IIdentityService _identityService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public ReactionService(
            IPostRepository postRepository,
            IReactionRepository reactionRepository,
            INotificationRepository notificationRepository,
            IIdentityService identityService,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _postRepository = postRepository;
            _reactionRepository = reactionRepository;
            _notificationRepository = notificationRepository;
            _identityService = identityService;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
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

            var existingReaction = await _reactionRepository.GetUserReactionAsync(currentUserId, ReactionTargetType.Post, postId);

            if (existingReaction != null)
            {
                if (existingReaction.Type == request.Type)
                {
                    _reactionRepository.Remove(existingReaction);
                    if (post.LikeCount > 0) post.LikeCount--;
                    await _unitOfWork.SaveChangesAsync();
                    var topAfterRemove = await _reactionRepository.GetTopReactionTypesAsync(postId);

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
            var reactions = await _reactionRepository.GetPostReactionsWithUsersAsync(postId);
            return reactions.Select(r => ReactionMappings.EntityToItemVModel(r.Reaction, r.User)).ToList();
        }
    }
}
