using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Entities;
using SL.Domain.Enums;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices;
using SL.Domain.VModels.User;
using SL.Services.Mappings;

namespace SL.Services.Services
{
    public class RelationshipService : IRelationshipService
    {
        private readonly IRelationshipRepository _relationshipRepository;
        private readonly IIdentityService _identityService;
        private readonly INotificationRepository _notificationRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public RelationshipService(
            IRelationshipRepository relationshipRepository,
            IIdentityService identityService,
            INotificationRepository notificationRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _relationshipRepository = relationshipRepository;
            _identityService = identityService;
            _notificationRepository = notificationRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<RelationshipActionResponse> ToggleFollowAsync(string targetUserId)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = Strings.Messages.UserNotAuthenticated };
            }

            if (currentUserId == targetUserId)
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = "You cannot follow yourself." };
            }

            var targetUser = await _identityService.FindByIdAsync(targetUserId);
            var currentUser = await _identityService.FindByIdAsync(currentUserId);
            if (targetUser == null || currentUser == null)
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = Strings.Messages.NotFound };
            }

            var existingFollow = await _relationshipRepository.GetDirectRelationshipAsync(
                currentUserId, targetUserId, RelationshipType.Follow);

            if (existingFollow != null)
            {
                _relationshipRepository.Remove(existingFollow);
                await _identityService.UpdateFollowCountersAsync(currentUserId, targetUserId, -1);
                await _unitOfWork.SaveChangesAsync();

                return new RelationshipActionResponse
                {
                    IsSuccess = true,
                    Message = $"Unfollowed {targetUser.UserName} successfully.",
                    Type = RelationshipType.Follow,
                    Status = null
                };
            }

            if (await _relationshipRepository.IsBlockedAsync(currentUserId, targetUserId))
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = "Cannot follow this user." };
            }

            var newFollow = new UserRelationship
            {
                SourceUserId = currentUserId,
                TargetUserId = targetUserId,
                Type = RelationshipType.Follow,
                Status = RelationshipStatus.Accepted,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUserId
            };

            await _relationshipRepository.AddAsync(newFollow);
            await _identityService.UpdateFollowCountersAsync(currentUserId, targetUserId, 1);

            await _notificationRepository.AddAsync(new Notification
            {
                ReceiverId = targetUserId,
                ActorId = currentUserId,
                Type = NotificationType.Followed,
                Message = $"{currentUser.FullName} started following you.",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUserId
            });

            await _unitOfWork.SaveChangesAsync();

            return new RelationshipActionResponse
            {
                IsSuccess = true,
                Message = $"Followed {targetUser.UserName} successfully.",
                Type = RelationshipType.Follow,
                Status = RelationshipStatus.Accepted
            };
        }

        public async Task<RelationshipActionResponse> SendFriendRequestAsync(string targetUserId)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = Strings.Messages.UserNotAuthenticated };
            }

            if (currentUserId == targetUserId)
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = "You cannot friend yourself." };
            }

            var targetUser = await _identityService.FindByIdAsync(targetUserId);
            if (targetUser == null)
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = Strings.Messages.NotFound };
            }

            if (await _relationshipRepository.IsBlockedAsync(currentUserId, targetUserId))
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = "Cannot send friend request to this user." };
            }

            if (await _relationshipRepository.IsFriendAsync(currentUserId, targetUserId))
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = "You are already friends with this user." };
            }

            var existingRequest = await _relationshipRepository.GetDirectRelationshipAsync(
                currentUserId, targetUserId, RelationshipType.FriendRequest, RelationshipStatus.Pending);

            if (existingRequest != null)
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = "Friend request already sent." };
            }

            // Nếu đối phương đã gửi lời mời trước đó -> Tự động chấp nhận thành bạn bè
            var incomingRequest = await _relationshipRepository.GetDirectRelationshipAsync(
                targetUserId, currentUserId, RelationshipType.FriendRequest, RelationshipStatus.Pending);

            if (incomingRequest != null)
            {
                incomingRequest.Type = RelationshipType.Friend;
                incomingRequest.Status = RelationshipStatus.Accepted;
                incomingRequest.UpdatedDate = DateTime.UtcNow;
                incomingRequest.UpdatedBy = currentUserId;
                await _unitOfWork.SaveChangesAsync();

                return new RelationshipActionResponse
                {
                    IsSuccess = true,
                    Message = "Friend request accepted automatically.",
                    Type = RelationshipType.Friend,
                    Status = RelationshipStatus.Accepted
                };
            }

            var request = new UserRelationship
            {
                SourceUserId = currentUserId,
                TargetUserId = targetUserId,
                Type = RelationshipType.FriendRequest,
                Status = RelationshipStatus.Pending,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUserId
            };

            await _relationshipRepository.AddAsync(request);
            await _unitOfWork.SaveChangesAsync();

            return new RelationshipActionResponse
            {
                IsSuccess = true,
                Message = "Friend request sent successfully.",
                Type = RelationshipType.FriendRequest,
                Status = RelationshipStatus.Pending
            };
        }

        public async Task<RelationshipActionResponse> AcceptFriendRequestAsync(long requestId)
        {
            var currentUserId = _currentUser.UserId;
            var request = await _relationshipRepository.GetByIdAsync(requestId);

            if (request == null || request.TargetUserId != currentUserId || request.Type != RelationshipType.FriendRequest)
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = "Friend request not found or unauthorized." };
            }

            request.Type = RelationshipType.Friend;
            request.Status = RelationshipStatus.Accepted;
            request.UpdatedDate = DateTime.UtcNow;
            request.UpdatedBy = currentUserId;

            await _unitOfWork.SaveChangesAsync();

            return new RelationshipActionResponse
            {
                IsSuccess = true,
                Message = "Friend request accepted.",
                Type = RelationshipType.Friend,
                Status = RelationshipStatus.Accepted
            };
        }

        public async Task<RelationshipActionResponse> DeclineFriendRequestAsync(long requestId)
        {
            var currentUserId = _currentUser.UserId;
            var request = await _relationshipRepository.GetByIdAsync(requestId);

            if (request == null || request.TargetUserId != currentUserId || request.Type != RelationshipType.FriendRequest)
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = "Friend request not found or unauthorized." };
            }

            _relationshipRepository.Remove(request);
            await _unitOfWork.SaveChangesAsync();

            return new RelationshipActionResponse
            {
                IsSuccess = true,
                Message = "Friend request declined."
            };
        }

        public async Task<RelationshipActionResponse> UnfriendAsync(string targetUserId)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = Strings.Messages.UserNotAuthenticated };
            }

            var friendRel = await _relationshipRepository.GetMutualRelationshipAsync(
                currentUserId, targetUserId, RelationshipType.Friend);

            if (friendRel == null)
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = "Not friends with this user." };
            }

            _relationshipRepository.Remove(friendRel);
            await _unitOfWork.SaveChangesAsync();

            return new RelationshipActionResponse
            {
                IsSuccess = true,
                Message = "Unfriended successfully."
            };
        }

        public async Task<RelationshipActionResponse> ToggleBlockAsync(string targetUserId)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = Strings.Messages.UserNotAuthenticated };
            }

            if (currentUserId == targetUserId)
            {
                return new RelationshipActionResponse { IsSuccess = false, Message = "Cannot block yourself." };
            }

            var blockRel = await _relationshipRepository.GetDirectRelationshipAsync(
                currentUserId, targetUserId, RelationshipType.Block);

            if (blockRel != null)
            {
                _relationshipRepository.Remove(blockRel);
                await _unitOfWork.SaveChangesAsync();
                return new RelationshipActionResponse { IsSuccess = true, Message = "User unblocked successfully." };
            }

            var allOldRelations = await _relationshipRepository.GetAllBetweenUsersAsync(currentUserId, targetUserId);
            foreach (var oldRel in allOldRelations.Where(r => r.Type == RelationshipType.Follow))
            {
                await _identityService.UpdateFollowCountersAsync(oldRel.SourceUserId, oldRel.TargetUserId, -1);
            }

            _relationshipRepository.RemoveRange(allOldRelations);

            await _relationshipRepository.AddAsync(new UserRelationship
            {
                SourceUserId = currentUserId,
                TargetUserId = targetUserId,
                Type = RelationshipType.Block,
                Status = RelationshipStatus.Accepted,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUserId
            });

            await _unitOfWork.SaveChangesAsync();
            return new RelationshipActionResponse { IsSuccess = true, Message = "User blocked successfully." };
        }

        public async Task<PaginationModel<UserSummaryVModel>> GetFollowersAsync(string userId, RelationshipFilterVModel filter)
        {
            var (total, users) = await _relationshipRepository.GetFollowersAsync(userId, filter);
            return new PaginationModel<UserSummaryVModel>
            {
                TotalRecords = total,
                Records = users.Select(u => UserMappings.EntityToSummary(u)).ToList()
            };
        }

        public async Task<PaginationModel<UserSummaryVModel>> GetFollowingAsync(string userId, RelationshipFilterVModel filter)
        {
            var (total, users) = await _relationshipRepository.GetFollowingAsync(userId, filter);
            return new PaginationModel<UserSummaryVModel>
            {
                TotalRecords = total,
                Records = users.Select(u => UserMappings.EntityToSummary(u)).ToList()
            };
        }

        public async Task<PaginationModel<UserSummaryVModel>> GetFriendsAsync(string userId, RelationshipFilterVModel filter)
        {
            var (total, users) = await _relationshipRepository.GetFriendsAsync(userId, filter);
            return new PaginationModel<UserSummaryVModel>
            {
                TotalRecords = total,
                Records = users.Select(u => UserMappings.EntityToSummary(u, isFriend: true)).ToList()
            };
        }

        public async Task<PaginationModel<UserSummaryVModel>> GetBlockedUsersAsync(RelationshipFilterVModel filter)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new PaginationModel<UserSummaryVModel>
                {
                    TotalRecords = 0,
                    Records = new List<UserSummaryVModel>()
                };
            }

            var (total, users) = await _relationshipRepository.GetBlockedUsersAsync(currentUserId, filter);
            return new PaginationModel<UserSummaryVModel>
            {
                TotalRecords = total,
                Records = users.Select(u => UserMappings.EntityToSummary(u)).ToList()
            };
        }

        public async Task<List<FriendRequestItemVModel>> GetPendingFriendRequestsAsync()
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new List<FriendRequestItemVModel>();
            }

            var records = await _relationshipRepository.GetPendingFriendRequestsAsync(currentUserId);
            return records.Select(r => new FriendRequestItemVModel
            {
                RequestId = r.RequestId,
                SenderId = r.SenderId,
                SenderUserName = r.SenderUserName,
                SenderFullName = r.SenderFullName,
                SenderAvatarUrl = r.SenderAvatarUrl,
                CreatedDate = r.CreatedDate
            }).ToList();
        }
    }
}
