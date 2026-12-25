using SL.Domain.Entities;
using SL.Domain.Enums;
using SL.Domain.VModels.Post;

namespace SL.Domain.Interfaces.Repositories
{
    public record PostReactionSummary(
        ReactionType? UserReaction,
        List<ReactionType> TopReactions,
        string? UserReactionEmoji = null,
        List<string>? TopReactionEmojis = null);

    public interface IPostRepository
    {
        Task<Post?> GetByIdAsync(long postId);
        Task<Post?> GetActiveByIdAsync(long postId, bool includeHashtags = false, bool includeRecipients = false);
        Task<Post?> GetActiveByIdWithDetailsAsync(long postId);
        Task<bool> IsPostRecipientAsync(long postId, string userId);
        Task<(long TotalRecords, List<Post> Posts)> GetFriendsFeedAsync(
            string currentUserId,
            IReadOnlyCollection<string> feedAuthorIds,
            IReadOnlyCollection<string> blockedUserIds,
            PostFilterVModel filter);
        Task<(long TotalRecords, List<Post> Posts)> GetUserPostsAsync(
            string targetUserId,
            bool isSelf,
            bool isFriend,
            PostFilterVModel filter,
            string? viewerUserId = null);
        Task<(long TotalRecords, List<Post> Posts)> GetPostsByHashtagAsync(
            string normalizedTag,
            string? currentUserId,
            IReadOnlyCollection<string> blockedUserIds,
            PostFilterVModel filter);
        Task<Dictionary<long, PostReactionSummary>> GetReactionSummariesForPostsAsync(
            IReadOnlyCollection<long> postIds,
            string? currentUserId);
        Task AddAsync(Post post);
        Task AddPostMediasAsync(IEnumerable<PostMedia> postMedias);
        Task<Hashtag?> GetHashtagByTagAsync(string normalizedTag);
        Task AddHashtagAsync(Hashtag hashtag);
        Task AddPostHashtagAsync(PostHashtag postHashtag);
        void RemovePostHashtags(IEnumerable<PostHashtag> postHashtags);
        Task AddPostRecipientsAsync(IEnumerable<PostRecipient> postRecipients);
        void RemovePostRecipients(IEnumerable<PostRecipient> postRecipients);
    }
}
