using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SL.Domain.Common.Helpers;
using SL.Domain.Entities;
using SL.Domain.Enums;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.VModels.Post;
using SL.Infrastructures.EntityFramework;

namespace SL.Infrastructures.Persistence.Repositories
{
    public class PostRepository : IPostRepository
    {
        private readonly SnapLifeContext _context;

        public PostRepository(SnapLifeContext context)
        {
            _context = context;
        }

        public Task<Post?> GetByIdAsync(long postId)
        {
            return _context.Posts.FindAsync(postId).AsTask();
        }

        public Task<Post?> GetActiveByIdAsync(long postId, bool includeHashtags = false, bool includeRecipients = false)
        {
            IQueryable<Post> query = _context.Posts;
            if (includeHashtags)
            {
                query = query.Include(p => p.PostHashtags)
                    .ThenInclude(ph => ph.Hashtag);
            }
            if (includeRecipients)
            {
                query = query.Include(p => p.PostRecipients);
            }

            return query.FirstOrDefaultAsync(p => p.Id == postId && p.IsActive == true);
        }

        public Task<Post?> GetActiveByIdWithDetailsAsync(long postId)
        {
            return _context.Posts
                .AsNoTracking()
                .Include(p => p.ExpenseCategory)
                .Include(p => p.PostRecipients)
                .Include(p => p.PostMedias.Where(pm => pm.IsActive == true).OrderBy(pm => pm.DisplayOrder))
                    .ThenInclude(pm => pm.File)
                .Include(p => p.PostHashtags)
                    .ThenInclude(ph => ph.Hashtag)
                .FirstOrDefaultAsync(p => p.Id == postId && p.IsActive == true);
        }

        public Task<bool> IsPostRecipientAsync(long postId, string userId)
        {
            return _context.PostRecipients
                .AsNoTracking()
                .AnyAsync(pr => pr.PostId == postId && pr.UserId == userId);
        }

        public async Task<(long TotalRecords, List<Post> Posts)> GetFriendsFeedAsync(
            string currentUserId,
            IReadOnlyCollection<string> feedAuthorIds,
            IReadOnlyCollection<string> blockedUserIds,
            PostFilterVModel filter)
        {
            var pageNumber = Math.Max(1, filter.PageNumber);
            var pageSize = Math.Clamp(filter.PageSize, 1, 100);

            var baseQuery = _context.Posts
                .AsNoTracking()
                .Where(BuildQueryable(filter, currentUserId))
                .Where(p => p.GroupId == null)
                .Where(p => !blockedUserIds.Contains(p.UserId) && feedAuthorIds.Contains(p.UserId))
                .Where(p =>
                    p.UserId == currentUserId
                    || p.Privacy == PrivacyLevel.Friends
                    || p.Privacy == PrivacyLevel.Public
                    || (p.Privacy == PrivacyLevel.SpecificFriends && p.PostRecipients.Any(r => r.UserId == currentUserId)));

            // CountAsync before heavy Includes
            var totalRecords = await baseQuery.CountAsync();

            var posts = await ApplyDetailIncludes(baseQuery)
                .OrderByDescending(p => p.CreatedDate)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (totalRecords, posts);
        }

        public async Task<(long TotalRecords, List<Post> Posts)> GetUserPostsAsync(
            string targetUserId,
            bool isSelf,
            bool isFriend,
            PostFilterVModel filter,
            string? viewerUserId = null)
        {
            var pageNumber = Math.Max(1, filter.PageNumber);
            var pageSize = Math.Clamp(filter.PageSize, 1, 100);
            var effectiveViewerId = isSelf ? targetUserId : viewerUserId;

            var baseQuery = _context.Posts
                .AsNoTracking()
                .Where(BuildQueryable(filter, effectiveViewerId))
                .Where(p => p.GroupId == null)
                .Where(p => p.UserId == targetUserId);

            if (!isSelf)
            {
                baseQuery = isFriend
                    ? baseQuery.Where(p =>
                        p.Privacy == PrivacyLevel.Friends
                        || p.Privacy == PrivacyLevel.Public
                        || (p.Privacy == PrivacyLevel.SpecificFriends
                            && !string.IsNullOrEmpty(viewerUserId)
                            && p.PostRecipients.Any(r => r.UserId == viewerUserId)))
                    : baseQuery.Where(p => p.Privacy == PrivacyLevel.Public);
            }

            var totalRecords = await baseQuery.CountAsync();

            var posts = await ApplyDetailIncludes(baseQuery)
                .OrderByDescending(p => p.IsPinned)
                .ThenByDescending(p => p.CreatedDate)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (totalRecords, posts);
        }

        public async Task<(long TotalRecords, List<Post> Posts)> GetPostsByHashtagAsync(
            string normalizedTag,
            string? currentUserId,
            IReadOnlyCollection<string> blockedUserIds,
            PostFilterVModel filter)
        {
            var pageNumber = Math.Max(1, filter.PageNumber);
            var pageSize = Math.Clamp(filter.PageSize, 1, 100);

            var baseQuery = _context.PostHashtags
                .AsNoTracking()
                .Where(ph => ph.Hashtag.Tag == normalizedTag && ph.Post.IsActive == true)
                .Select(ph => ph.Post)
                .Where(BuildQueryable(filter, currentUserId))
                .Where(p => p.GroupId == null)
                .Where(p => !blockedUserIds.Contains(p.UserId))
                .Where(p => p.Privacy == PrivacyLevel.Public || p.UserId == currentUserId);

            var totalRecords = await baseQuery.CountAsync();

            var posts = await ApplyDetailIncludes(baseQuery)
                .OrderByDescending(p => p.CreatedDate)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (totalRecords, posts);
        }

        public async Task<Dictionary<long, PostReactionSummary>> GetReactionSummariesForPostsAsync(
            IReadOnlyCollection<long> postIds,
            string? currentUserId)
        {
            if (postIds.Count == 0) return new Dictionary<long, PostReactionSummary>();

            var allReactions = await _context.Reactions
                .AsNoTracking()
                .Where(r => r.TargetType == ReactionTargetType.Post
                         && postIds.Contains(r.TargetId)
                         && r.IsActive == true)
                .Select(r => new { r.TargetId, r.UserId, r.Type, r.Emoji })
                .ToListAsync();

            var byPost = allReactions
                .GroupBy(r => r.TargetId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var result = new Dictionary<long, PostReactionSummary>(postIds.Count);
            foreach (var postId in postIds)
            {
                if (!byPost.TryGetValue(postId, out var items))
                {
                    result[postId] = new PostReactionSummary(
                        null,
                        new List<ReactionType>(),
                        null,
                        new List<string>());
                    continue;
                }

                var mine = !string.IsNullOrEmpty(currentUserId)
                    ? items.FirstOrDefault(x => x.UserId == currentUserId)
                    : null;

                ReactionType? userReaction = mine?.Type;
                string? userReactionEmoji = mine != null
                    ? ReactionEmojiHelper.ResolveEmoji(mine.Type, mine.Emoji)
                    : null;

                var topReactions = items
                    .GroupBy(x => x.Type)
                    .OrderByDescending(g => g.Count())
                    .Select(g => g.Key)
                    .Take(3)
                    .ToList();

                var topReactionEmojis = items
                    .Select(x => ReactionEmojiHelper.ResolveEmoji(x.Type, x.Emoji))
                    .GroupBy(ReactionEmojiHelper.CanonicalKey)
                    .OrderByDescending(g => g.Count())
                    .Select(g => g.First())
                    .Take(3)
                    .ToList();

                result[postId] = new PostReactionSummary(
                    userReaction,
                    topReactions,
                    userReactionEmoji,
                    topReactionEmojis);
            }

            return result;
        }

        public async Task AddAsync(Post post)
        {
            await _context.Posts.AddAsync(post);
        }

        public async Task AddPostMediasAsync(IEnumerable<PostMedia> postMedias)
        {
            await _context.PostMedias.AddRangeAsync(postMedias);
        }

        public Task<Hashtag?> GetHashtagByTagAsync(string normalizedTag)
        {
            return _context.Hashtags.FirstOrDefaultAsync(h => h.Tag == normalizedTag);
        }

        public async Task AddHashtagAsync(Hashtag hashtag)
        {
            await _context.Hashtags.AddAsync(hashtag);
        }

        public async Task AddPostHashtagAsync(PostHashtag postHashtag)
        {
            await _context.PostHashtags.AddAsync(postHashtag);
        }

        public void RemovePostHashtags(IEnumerable<PostHashtag> postHashtags)
        {
            _context.PostHashtags.RemoveRange(postHashtags);
        }

        public async Task AddPostRecipientsAsync(IEnumerable<PostRecipient> postRecipients)
        {
            await _context.PostRecipients.AddRangeAsync(postRecipients);
        }

        public void RemovePostRecipients(IEnumerable<PostRecipient> postRecipients)
        {
            _context.PostRecipients.RemoveRange(postRecipients);
        }

        private static IQueryable<Post> ApplyDetailIncludes(IQueryable<Post> query)
        {
            return query
                .Include(p => p.ExpenseCategory)
                .Include(p => p.PostRecipients)
                .Include(p => p.PostMedias.Where(pm => pm.IsActive == true).OrderBy(pm => pm.DisplayOrder))
                    .ThenInclude(pm => pm.File)
                .Include(p => p.PostHashtags)
                    .ThenInclude(ph => ph.Hashtag);
        }

        private static Expression<Func<Post, bool>> BuildQueryable(PostFilterVModel fParams, string? currentUserId)
        {
            var hasExpenseFilter =
                (fParams.IsExpenseOnly.HasValue && fParams.IsExpenseOnly.Value) ||
                fParams.ExpenseCategoryId.HasValue ||
                fParams.MinAmount.HasValue ||
                fParams.MaxAmount.HasValue;

            return p =>
                // Always hide soft-deleted posts regardless of client query parameters
                p.IsActive == true &&
                (!fParams.GroupId.HasValue ? p.GroupId == null : p.GroupId == fParams.GroupId.Value) &&
                // Private expense filters only ever match the authenticated owner's own posts
                (!hasExpenseFilter || (!string.IsNullOrEmpty(currentUserId) && p.UserId == currentUserId && p.IsExpense)) &&
                (!fParams.ExpenseCategoryId.HasValue || p.ExpenseCategoryId == fParams.ExpenseCategoryId.Value) &&
                (!fParams.MinAmount.HasValue || p.Amount >= fParams.MinAmount.Value) &&
                (!fParams.MaxAmount.HasValue || p.Amount <= fParams.MaxAmount.Value) &&
                (string.IsNullOrEmpty(fParams.SearchString)
                    || (p.Content != null && p.Content.Contains(fParams.SearchString))
                    || (!string.IsNullOrEmpty(currentUserId) && p.UserId == currentUserId && p.FoodName != null && p.FoodName.Contains(fParams.SearchString))) &&
                (!fParams.FromDate.HasValue || p.CreatedDate >= fParams.FromDate.Value) &&
                (!fParams.ToDate.HasValue || p.CreatedDate <= fParams.ToDate.Value);
        }
    }
}
