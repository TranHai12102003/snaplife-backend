using SL.Domain.Common.Helpers;
using SL.Domain.Entities;
using SL.Domain.Enums;
using SL.Domain.VModels.Post;
using SL.Domain.VModels.User;

namespace SL.Services.Mappings
{
    public static class PostMappings
    {
        public static Post CreateRequestToEntity(PostCreateRequest request, string userId)
        {
            return new Post
            {
                UserId = userId,
                Content = request.Content,
                LocationName = request.LocationName,
                Latitude = request.Latitude,
                Longitude = request.Longitude,
                Privacy = request.Privacy,
                IsPinned = false,
                IsExpense = request.IsExpense,
                Amount = request.IsExpense ? request.Amount : null,
                Currency = request.Currency ?? "VND",
                FoodName = request.IsExpense ? request.FoodName : null,
                ExpenseCategoryId = request.IsExpense ? request.ExpenseCategoryId : null,
                ShowAmountToFriends = false,
                GroupId = request.GroupId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = userId,
                IsActive = true
            };
        }

        public static string? GetPrimaryThumbnailUrl(Post? post)
        {
            if (post?.PostMedias == null || post.PostMedias.Count == 0)
            {
                return null;
            }

            return post.PostMedias
                .Where(pm => pm.IsActive == true && pm.File != null && !string.IsNullOrEmpty(pm.File.FilePath))
                .OrderBy(pm => pm.DisplayOrder)
                .Select(pm => pm.File!.FilePath)
                .FirstOrDefault();
        }

        public static PostMediaVModel MediaToVModel(PostMedia pm)
        {
            return new PostMediaVModel
            {
                Id = pm.Id,
                FileId = pm.FileId,
                FileUrl = pm.File?.FilePath ?? string.Empty,
                ThumbnailUrl = null,
                MediaType = pm.MediaType,
                DisplayOrder = pm.DisplayOrder
            };
        }

        public static PostDetailVModel EntityToDetailVModel(
            Post post,
            AppUser? author,
            string? currentUserId,
            ReactionType? userReaction = null,
            List<ReactionType>? topReactions = null,
            string? userReactionEmoji = null,
            List<string>? topReactionEmojis = null)
        {
            bool isSelf = !string.IsNullOrEmpty(currentUserId) && currentUserId == post.UserId;
            string? resolvedUserEmoji = !isSelf
                ? (!string.IsNullOrWhiteSpace(userReactionEmoji)
                    ? userReactionEmoji
                    : (userReaction.HasValue ? ReactionEmojiHelper.ToDefaultEmoji(userReaction.Value) : null))
                : null;
            List<string> resolvedTopEmojis = isSelf
                ? (topReactionEmojis != null && topReactionEmojis.Count > 0
                    ? topReactionEmojis
                    : (topReactions ?? new List<ReactionType>())
                        .Select(ReactionEmojiHelper.ToDefaultEmoji)
                        .Distinct()
                        .ToList())
                : new List<string>();

            return new PostDetailVModel
            {
                Id = post.Id,
                Content = post.Content,
                LocationName = post.LocationName,
                Latitude = post.Latitude,
                Longitude = post.Longitude,
                Privacy = post.Privacy,
                RecipientUserIds = isSelf && post.Privacy == PrivacyLevel.SpecificFriends && post.PostRecipients != null
                    ? post.PostRecipients.Select(r => r.UserId).Distinct().ToList()
                    : null,
                IsPinned = post.IsPinned,
                CreatedDate = post.CreatedDate,
                Author = author != null ? UserMappings.EntityToSummary(author) : new UserSummaryVModel(),
                Medias = post.PostMedias != null
                    ? post.PostMedias
                        .Where(pm => pm.IsActive == true)
                        .OrderBy(pm => pm.DisplayOrder)
                        .Select(MediaToVModel)
                        .ToList()
                    : new List<PostMediaVModel>(),
                Hashtags = post.PostHashtags != null
                    ? post.PostHashtags
                        .Select(ph => ph.Hashtag?.Tag ?? string.Empty)
                        .Where(t => !string.IsNullOrEmpty(t))
                        .ToList()
                    : new List<string>(),
                IsExpense = isSelf && post.IsExpense,
                Amount = isSelf && post.IsExpense ? post.Amount : null,
                Currency = isSelf && post.IsExpense ? post.Currency : null,
                FoodName = isSelf && post.IsExpense ? post.FoodName : null,
                ExpenseCategoryId = isSelf && post.IsExpense ? post.ExpenseCategoryId : null,
                ExpenseCategoryName = isSelf && post.IsExpense ? post.ExpenseCategory?.Name : null,
                ShowAmountToFriends = false,
                GroupId = post.GroupId,
                LikeCount = isSelf ? post.LikeCount : 0,
                CommentCount = post.CommentCount,
                ShareCount = post.ShareCount,
                IsOwner = isSelf,
                UserReaction = isSelf ? null : userReaction,
                UserReactionEmoji = resolvedUserEmoji,
                TopReactions = isSelf ? (topReactions ?? new List<ReactionType>()) : new List<ReactionType>(),
                TopReactionEmojis = resolvedTopEmojis
            };
        }
    }
}
