using SL.Domain.Entities;
using SL.Domain.Enums;
using SL.Domain.VModels.User;

namespace SL.Domain.Interfaces.Repositories
{
    public record PendingFriendRequestRecord(
        long RequestId,
        string SenderId,
        string? SenderUserName,
        string? SenderFullName,
        string? SenderAvatarUrl,
        DateTime? CreatedDate);

    public interface IRelationshipRepository
    {
        Task<UserRelationship?> GetByIdAsync(long id);
        Task<UserRelationship?> GetDirectRelationshipAsync(string sourceUserId, string targetUserId, RelationshipType type, RelationshipStatus? status = null);
        Task<UserRelationship?> GetMutualRelationshipAsync(string userId1, string userId2, RelationshipType type, RelationshipStatus? status = null);
        Task<List<UserRelationship>> GetAllBetweenUsersAsync(string userId1, string userId2);
        Task<List<string>> GetFriendIdsAsync(string userId);
        Task<List<string>> GetBlockedUserIdsAsync(string userId);
        Task<HashSet<string>> GetFollowingIdsAsync(string userId);
        Task<HashSet<string>> GetSentFriendRequestIdsAsync(string userId);
        Task<bool> IsFriendAsync(string userId1, string userId2);
        Task<bool> IsBlockedAsync(string userId1, string userId2);
        Task<int> CountFriendsAsync(string userId);
        Task<(long TotalRecords, List<AppUser> Users)> GetFollowersAsync(string userId, RelationshipFilterVModel filter);
        Task<(long TotalRecords, List<AppUser> Users)> GetFollowingAsync(string userId, RelationshipFilterVModel filter);
        Task<(long TotalRecords, List<AppUser> Users)> GetFriendsAsync(string userId, RelationshipFilterVModel filter);
        Task<(long TotalRecords, List<AppUser> Users)> GetBlockedUsersAsync(string userId, RelationshipFilterVModel filter);
        Task<List<PendingFriendRequestRecord>> GetPendingFriendRequestsAsync(string targetUserId);
        Task AddAsync(UserRelationship relationship);
        void Remove(UserRelationship relationship);
        void RemoveRange(IEnumerable<UserRelationship> relationships);
    }
}
