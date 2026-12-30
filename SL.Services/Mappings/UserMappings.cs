using SL.Domain.Entities;
using SL.Domain.VModels.User;

namespace SL.Services.Mappings
{
    public static class UserMappings
    {
        public static UserSummaryVModel EntityToSummary(
            AppUser entity,
            bool isFriend = false,
            bool isFollowing = false,
            bool hasSentFriendRequest = false)
        {
            return new UserSummaryVModel
            {
                Id = entity.Id,
                UserName = entity.UserName,
                FullName = entity.FullName,
                AvatarUrl = entity.AvatarUrl,
                Bio = entity.Bio,
                IsVerified = entity.IsVerified,
                IsFriend = isFriend,
                IsFollowing = isFollowing,
                HasSentFriendRequest = hasSentFriendRequest
            };
        }

        public static UserProfileVModel EntityToProfile(
            AppUser entity,
            int friendsCount,
            bool isFollowing = false,
            bool isFollowedBy = false,
            bool isFriend = false,
            bool hasSentFriendRequest = false,
            bool hasReceivedFriendRequest = false,
            bool isBlocked = false,
            bool includePrivateFields = false)
        {
            return new UserProfileVModel
            {
                Id = entity.Id,
                UserName = entity.UserName,
                Email = includePrivateFields ? entity.Email : null,
                FirstName = entity.FirstName,
                LastName = entity.LastName,
                FullName = entity.FullName,
                AvatarUrl = entity.AvatarUrl,
                CoverImageUrl = entity.CoverImageUrl,
                Sex = entity.Sex,
                Birthday = includePrivateFields ? entity.Birthday : null,
                Address = includePrivateFields ? entity.Address : null,
                Bio = entity.Bio,
                IsPrivate = entity.IsPrivate,
                IsVerified = entity.IsVerified,
                FollowersCount = entity.FollowersCount,
                FollowingCount = entity.FollowingCount,
                FriendsCount = friendsCount,
                PostsCount = entity.PostsCount,
                CreatedDate = entity.CreatedDate,
                IsFollowing = isFollowing,
                IsFollowedBy = isFollowedBy,
                IsFriend = isFriend,
                HasSentFriendRequest = hasSentFriendRequest,
                HasReceivedFriendRequest = hasReceivedFriendRequest,
                IsBlocked = isBlocked
            };
        }
    }
}
