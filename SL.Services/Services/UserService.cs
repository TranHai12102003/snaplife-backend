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
    public class UserService : IUserService
    {
        private readonly IIdentityService _identityService;
        private readonly IUserQueryRepository _userQueryRepository;
        private readonly IRelationshipRepository _relationshipRepository;
        private readonly IUserSettingsRepository _userSettingsRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public UserService(
            IIdentityService identityService,
            IUserQueryRepository userQueryRepository,
            IRelationshipRepository relationshipRepository,
            IUserSettingsRepository userSettingsRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _identityService = identityService;
            _userQueryRepository = userQueryRepository;
            _relationshipRepository = relationshipRepository;
            _userSettingsRepository = userSettingsRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<UserProfileVModel?> GetProfileAsync(string userIdOrUserName)
        {
            if (string.IsNullOrWhiteSpace(userIdOrUserName)) return null;

            var targetUser = await _identityService.FindByIdAsync(userIdOrUserName)
                             ?? await _identityService.FindByUserNameAsync(userIdOrUserName);

            if (targetUser == null || targetUser.IsActive != true) return null;

            var friendsCount = await _relationshipRepository.CountFriendsAsync(targetUser.Id);

            bool isFollowing = false;
            bool isFollowedBy = false;
            bool isFriend = false;
            bool hasSentFriendRequest = false;
            bool hasReceivedFriendRequest = false;
            bool isBlocked = false;

            var currentUserId = _currentUser.UserId;
            var isSelf = !string.IsNullOrEmpty(currentUserId) && currentUserId == targetUser.Id;
            if (!string.IsNullOrEmpty(currentUserId) && !isSelf)
            {
                var relationships = await _relationshipRepository.GetAllBetweenUsersAsync(currentUserId, targetUser.Id);

                // Respect reverse block: if target user blocked current user, hide profile completely
                var isBlockedByTarget = relationships.Any(r => r.SourceUserId == targetUser.Id
                                                            && r.TargetUserId == currentUserId
                                                            && r.Type == RelationshipType.Block
                                                            && r.IsActive == true);
                if (isBlockedByTarget)
                {
                    return null;
                }

                isFollowing = relationships.Any(r => r.SourceUserId == currentUserId
                                                  && r.TargetUserId == targetUser.Id
                                                  && r.Type == RelationshipType.Follow
                                                  && r.IsActive == true);

                isFollowedBy = relationships.Any(r => r.SourceUserId == targetUser.Id
                                                   && r.TargetUserId == currentUserId
                                                   && r.Type == RelationshipType.Follow
                                                   && r.IsActive == true);

                isFriend = relationships.Any(r => r.Type == RelationshipType.Friend
                                               && r.Status == RelationshipStatus.Accepted
                                               && r.IsActive == true);

                hasSentFriendRequest = relationships.Any(r => r.SourceUserId == currentUserId
                                                           && r.TargetUserId == targetUser.Id
                                                           && r.Type == RelationshipType.FriendRequest
                                                           && r.Status == RelationshipStatus.Pending
                                                           && r.IsActive == true);

                hasReceivedFriendRequest = relationships.Any(r => r.SourceUserId == targetUser.Id
                                                               && r.TargetUserId == currentUserId
                                                               && r.Type == RelationshipType.FriendRequest
                                                               && r.Status == RelationshipStatus.Pending
                                                               && r.IsActive == true);

                isBlocked = relationships.Any(r => r.SourceUserId == currentUserId
                                                && r.TargetUserId == targetUser.Id
                                                && r.Type == RelationshipType.Block
                                                && r.IsActive == true);
            }

            return UserMappings.EntityToProfile(
                targetUser,
                friendsCount,
                isFollowing,
                isFollowedBy,
                isFriend,
                hasSentFriendRequest,
                hasReceivedFriendRequest,
                isBlocked,
                includePrivateFields: isSelf);
        }

        public async Task<ResponseResult> UpdateProfileAsync(UpdateProfileRequest request)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated);
            }

            var user = await _identityService.FindByIdAsync(currentUserId);
            if (user == null)
            {
                return new ErrorResponseResult(Strings.Messages.NotFound);
            }

            if (request.FirstName != null) user.FirstName = request.FirstName.Trim();
            if (request.LastName != null) user.LastName = request.LastName.Trim();
            if (request.AvatarUrl != null) user.AvatarUrl = request.AvatarUrl.Trim();
            if (request.Bio != null) user.Bio = request.Bio.Trim();
            if (request.Address != null) user.Address = request.Address.Trim();
            if (request.Sex.HasValue) user.Sex = request.Sex.Value;
            if (request.Birthday.HasValue) user.Birthday = request.Birthday.Value;
            if (request.IsPrivate.HasValue) user.IsPrivate = request.IsPrivate.Value;

            user.UpdatedDate = DateTime.UtcNow;
            user.UpdatedBy = currentUserId;

            var result = await _identityService.UpdateProfileAsync(user);
            if (!result.Succeeded)
            {
                return new ErrorResponseResult("Failed to update profile.");
            }

            return new SuccessResponseResult(await GetProfileAsync(user.Id), "Profile updated successfully.");
        }

        public async Task<ResponseResult> GetSettingsAsync()
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(
                    Strings.Messages.UserNotAuthenticated,
                    PermissionConstants.ErrorCodes.Unauthenticated);
            }

            var user = await _identityService.FindByIdAsync(currentUserId);
            if (user == null || user.IsActive != true)
            {
                return new ErrorResponseResult(
                    Strings.Messages.NotFound,
                    PermissionConstants.ErrorCodes.NotFound);
            }

            var settings = await _userSettingsRepository.GetByUserIdAsync(currentUserId);

            return new SuccessResponseResult(new UserSettingsVModel
            {
                IsPrivate = user.IsPrivate,
                MonthlyExpenseBudget = settings?.MonthlyExpenseBudget
            });
        }

        public async Task<ResponseResult> UpdateSettingsAsync(UpdateUserSettingsRequest request)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(
                    Strings.Messages.UserNotAuthenticated,
                    PermissionConstants.ErrorCodes.Unauthenticated);
            }

            if (request == null)
            {
                return new ErrorResponseResult(
                    "Dữ liệu cài đặt không hợp lệ.",
                    PermissionConstants.ErrorCodes.ValidationError);
            }

            if (!request.ClearMonthlyExpenseBudget &&
                request.MonthlyExpenseBudget.HasValue &&
                request.MonthlyExpenseBudget.Value <= 0)
            {
                return new ErrorResponseResult(
                    "Hạn mức ngân sách tháng phải lớn hơn 0.",
                    PermissionConstants.ErrorCodes.ValidationError);
            }

            var user = await _identityService.FindByIdAsync(currentUserId);
            if (user == null || user.IsActive != true)
            {
                return new ErrorResponseResult(
                    Strings.Messages.NotFound,
                    PermissionConstants.ErrorCodes.NotFound);
            }

            if (request.IsPrivate.HasValue && user.IsPrivate != request.IsPrivate.Value)
            {
                user.IsPrivate = request.IsPrivate.Value;
                user.UpdatedDate = DateTime.UtcNow;
                user.UpdatedBy = currentUserId;

                var updateUserResult = await _identityService.UpdateProfileAsync(user);
                if (!updateUserResult.Succeeded)
                {
                    return new ErrorResponseResult("Không thể cập nhật cài đặt quyền riêng tư.");
                }
            }

            var settings = await _userSettingsRepository.GetByUserIdAsync(currentUserId);

            if (request.ClearMonthlyExpenseBudget)
            {
                if (settings != null && settings.MonthlyExpenseBudget != null)
                {
                    settings.MonthlyExpenseBudget = null;
                    settings.UpdatedDate = DateTime.UtcNow;
                    settings.UpdatedBy = currentUserId;
                    await _unitOfWork.SaveChangesAsync();
                }
            }
            else if (request.MonthlyExpenseBudget.HasValue)
            {
                var normalizedBudget = Math.Round(request.MonthlyExpenseBudget.Value, 2);
                if (settings == null)
                {
                    settings = new UserSettings
                    {
                        UserId = currentUserId,
                        MonthlyExpenseBudget = normalizedBudget,
                        CreatedDate = DateTime.UtcNow,
                        CreatedBy = currentUserId,
                        IsActive = true
                    };
                    await _userSettingsRepository.AddAsync(settings);
                    await _unitOfWork.SaveChangesAsync();
                }
                else if (settings.MonthlyExpenseBudget != normalizedBudget)
                {
                    settings.MonthlyExpenseBudget = normalizedBudget;
                    settings.UpdatedDate = DateTime.UtcNow;
                    settings.UpdatedBy = currentUserId;
                    await _unitOfWork.SaveChangesAsync();
                }
            }

            return new SuccessResponseResult(
                new UserSettingsVModel
                {
                    IsPrivate = user.IsPrivate,
                    MonthlyExpenseBudget = settings?.MonthlyExpenseBudget
                },
                "Cập nhật cài đặt thành công.");
        }

        public async Task<PaginationModel<UserSummaryVModel>> SearchUsersAsync(UserSearchFilterVModel filter)
        {
            var currentUserId = _currentUser.UserId;
            var excludeIds = new HashSet<string>();
            var followings = new HashSet<string>();
            var friendIds = new HashSet<string>();
            var sentRequestIds = new HashSet<string>();

            if (!string.IsNullOrEmpty(currentUserId))
            {
                excludeIds.Add(currentUserId);
                var blockedIds = await _relationshipRepository.GetBlockedUserIdsAsync(currentUserId);
                foreach (var blockedId in blockedIds)
                {
                    excludeIds.Add(blockedId);
                }

                followings = await _relationshipRepository.GetFollowingIdsAsync(currentUserId);
                friendIds = (await _relationshipRepository.GetFriendIdsAsync(currentUserId)).ToHashSet();
                sentRequestIds = await _relationshipRepository.GetSentFriendRequestIdsAsync(currentUserId);
            }

            var (total, users) = await _userQueryRepository.SearchUsersAsync(filter, excludeIds, friendIds);

            var summaries = users
                .Select(u => UserMappings.EntityToSummary(
                    u,
                    isFriend: friendIds.Contains(u.Id),
                    isFollowing: followings.Contains(u.Id),
                    hasSentFriendRequest: sentRequestIds.Contains(u.Id)))
                .ToList();

            return new PaginationModel<UserSummaryVModel>
            {
                TotalRecords = total,
                Records = summaries
            };
        }
    }
}
