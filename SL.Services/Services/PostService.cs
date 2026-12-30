using System.Text.RegularExpressions;
using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Entities;
using SL.Domain.Enums;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices;
using SL.Domain.VModels.Post;
using SL.Services.Mappings;

namespace SL.Services.Services
{
    public class PostService : IPostService
    {
        private readonly IPostRepository _postRepository;
        private readonly IFileRepository _fileRepository;
        private readonly IRelationshipRepository _relationshipRepository;
        private readonly IExpenseRepository _expenseRepository;
        private readonly IPostVisibilityService _postVisibility;
        private readonly IIdentityService _identityService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public PostService(
            IPostRepository postRepository,
            IFileRepository fileRepository,
            IRelationshipRepository relationshipRepository,
            IExpenseRepository expenseRepository,
            IPostVisibilityService postVisibility,
            IIdentityService identityService,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _postRepository = postRepository;
            _fileRepository = fileRepository;
            _relationshipRepository = relationshipRepository;
            _expenseRepository = expenseRepository;
            _postVisibility = postVisibility;
            _identityService = identityService;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<ResponseResult> CreatePostAsync(PostCreateRequest request)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated);
            }

            var currentUser = await _identityService.FindByIdAsync(currentUserId);
            if (currentUser == null || currentUser.IsActive != true)
            {
                return new ErrorResponseResult("User account not found or inactive.");
            }

            var expenseValidationError = await ValidateExpenseInputsAsync(
                currentUserId,
                request.IsExpense,
                request.Amount,
                request.ExpenseCategoryId);
            if (expenseValidationError != null)
            {
                return new ErrorResponseResult(expenseValidationError);
            }

            List<string> validRecipientIds = new();
            if (request.Privacy == PrivacyLevel.SpecificFriends)
            {
                validRecipientIds = await ResolveValidRecipientIdsAsync(currentUserId, request.RecipientUserIds);
                if (validRecipientIds.Count == 0)
                {
                    return new ErrorResponseResult("Vui lòng chọn ít nhất một người bạn hợp lệ để chia sẻ.");
                }
            }

            var post = PostMappings.CreateRequestToEntity(request, currentUserId);

            await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                await _postRepository.AddAsync(post);
                await _unitOfWork.SaveChangesAsync();

                // 0. Gắn danh sách bạn bè được phép xem nếu chọn SpecificFriends
                if (validRecipientIds.Count > 0)
                {
                    var nowUtc = DateTime.UtcNow;
                    await _postRepository.AddPostRecipientsAsync(validRecipientIds.Select(uid => new PostRecipient
                    {
                        PostId = post.Id,
                        UserId = uid,
                        CreatedDate = nowUtc
                    }));
                }

                // 1. Gắn ảnh/video đính kèm từ MediaFiles
                if (request.MediaFileIds != null && request.MediaFileIds.Count > 0)
                {
                    var files = await _fileRepository.GetActiveByIdsAsync(request.MediaFileIds);
                    var postMedias = new List<PostMedia>();
                    int order = 0;

                    foreach (var fileId in request.MediaFileIds)
                    {
                        var file = files.FirstOrDefault(f =>
                            f.Id == fileId &&
                            (string.IsNullOrEmpty(f.CreatedBy) || string.Equals(f.CreatedBy, currentUserId, StringComparison.Ordinal)));
                        if (file != null)
                        {
                            postMedias.Add(new PostMedia
                            {
                                PostId = post.Id,
                                FileId = file.Id,
                                DisplayOrder = order++,
                                MediaType = file.FileType,
                                CreatedDate = DateTime.UtcNow,
                                CreatedBy = currentUserId,
                                IsActive = true
                            });
                        }
                    }

                    if (postMedias.Count > 0)
                    {
                        await _postRepository.AddPostMediasAsync(postMedias);
                    }
                }

                // 2. Trích xuất Hashtags tự động từ nội dung (Regex #\w+)
                await ProcessHashtagsAsync(post.Id, request.Content);

                // 3. Tăng tổng số bài viết của User
                await _identityService.IncrementPostsCountAsync(currentUserId, 1);

                await _unitOfWork.SaveChangesAsync();
            });

            return new SuccessResponseResult(new { PostId = post.Id }, "Snap created successfully.");
        }

        public async Task<ResponseResult> UpdatePostAsync(long postId, PostUpdateRequest request)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated);
            }

            var post = await _postRepository.GetActiveByIdAsync(postId, includeHashtags: true, includeRecipients: true);
            if (post == null)
            {
                return new ErrorResponseResult("Snap not found.");
            }

            if (post.UserId != currentUserId)
            {
                return new ErrorResponseResult(
                    "You are not authorized to update this Snap.",
                    PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
            }

            var expenseValidationError = await ValidateExpenseInputsAsync(
                currentUserId,
                request.IsExpense,
                request.Amount,
                request.ExpenseCategoryId);
            if (expenseValidationError != null)
            {
                return new ErrorResponseResult(expenseValidationError);
            }

            List<string> validRecipientIds = new();
            if (request.Privacy == PrivacyLevel.SpecificFriends)
            {
                validRecipientIds = await ResolveValidRecipientIdsAsync(currentUserId, request.RecipientUserIds);
                if (validRecipientIds.Count == 0)
                {
                    return new ErrorResponseResult("Vui lòng chọn ít nhất một người bạn hợp lệ để chia sẻ.");
                }
            }

            var oldContent = post.Content;
            post.Content = request.Content;
            post.LocationName = request.LocationName;
            post.Latitude = request.Latitude;
            post.Longitude = request.Longitude;
            post.Privacy = request.Privacy;
            post.IsPinned = request.IsPinned;
            post.IsExpense = request.IsExpense;
            post.Amount = request.IsExpense ? request.Amount : null;
            post.Currency = request.Currency ?? "VND";
            post.FoodName = request.IsExpense ? request.FoodName : null;
            post.ExpenseCategoryId = request.IsExpense ? request.ExpenseCategoryId : null;
            post.ShowAmountToFriends = false;
            post.UpdatedDate = DateTime.UtcNow;
            post.UpdatedBy = currentUserId;

            await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                if (post.PostRecipients.Count > 0)
                {
                    _postRepository.RemovePostRecipients(post.PostRecipients);
                }
                if (validRecipientIds.Count > 0)
                {
                    var nowUtc = DateTime.UtcNow;
                    await _postRepository.AddPostRecipientsAsync(validRecipientIds.Select(uid => new PostRecipient
                    {
                        PostId = post.Id,
                        UserId = uid,
                        CreatedDate = nowUtc
                    }));
                }

                if (oldContent != request.Content)
                {
                    await SyncPostHashtagsAsync(post, request.Content);
                }

                await _unitOfWork.SaveChangesAsync();
            });

            return new SuccessResponseResult("Snap updated successfully.");
        }

        public async Task<ResponseResult> DeletePostAsync(long postId)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated);
            }

            var post = await _postRepository.GetActiveByIdAsync(postId, includeHashtags: true);
            if (post == null)
            {
                return new ErrorResponseResult("Snap not found.");
            }

            if (post.UserId != currentUserId)
            {
                return new ErrorResponseResult(
                    "You are not authorized to delete this Snap.",
                    PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
            }

            await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                post.IsActive = false;
                post.UpdatedDate = DateTime.UtcNow;
                post.UpdatedBy = currentUserId;

                foreach (var ph in post.PostHashtags)
                {
                    if (ph.Hashtag != null && ph.Hashtag.UsageCount > 0)
                    {
                        ph.Hashtag.UsageCount--;
                    }
                }

                await _identityService.IncrementPostsCountAsync(currentUserId, -1);
                await _unitOfWork.SaveChangesAsync();
            });

            return new SuccessResponseResult("Snap deleted successfully.");
        }

        public async Task<ResponseResult> TogglePinPostAsync(long postId)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated);
            }

            var post = await _postRepository.GetActiveByIdAsync(postId);
            if (post == null)
            {
                return new ErrorResponseResult("Snap not found.");
            }

            if (post.UserId != currentUserId)
            {
                return new ErrorResponseResult(
                    "You are not authorized to pin this Snap.",
                    PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
            }

            post.IsPinned = !post.IsPinned;
            post.UpdatedDate = DateTime.UtcNow;
            post.UpdatedBy = currentUserId;

            await _unitOfWork.SaveChangesAsync();

            return new SuccessResponseResult(new { IsPinned = post.IsPinned }, post.IsPinned ? "Snap pinned." : "Snap unpinned.");
        }

        public async Task<PostDetailVModel?> GetPostByIdAsync(long postId)
        {
            var currentUserId = _currentUser.UserId;

            var post = await _postRepository.GetActiveByIdWithDetailsAsync(postId);
            if (post == null || !await _postVisibility.CanViewPostAsync(post, currentUserId))
            {
                return null;
            }

            var mapped = await MapPostsToDetailVModelsAsync(new List<Post> { post }, currentUserId);
            return mapped.FirstOrDefault();
        }

        public async Task<PaginationModel<PostDetailVModel>> GetFriendsFeedAsync(PostFilterVModel filter)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new PaginationModel<PostDetailVModel> { TotalRecords = 0, Records = new List<PostDetailVModel>() };
            }

            var friendIds = await _relationshipRepository.GetFriendIdsAsync(currentUserId);
            var feedAuthorIds = new HashSet<string>(friendIds) { currentUserId };
            var blockedUserIds = await _relationshipRepository.GetBlockedUserIdsAsync(currentUserId);

            if (!string.IsNullOrWhiteSpace(filter.AuthorId))
            {
                var targetAuthorId = filter.AuthorId.Trim();
                if (!feedAuthorIds.Contains(targetAuthorId) || blockedUserIds.Contains(targetAuthorId))
                {
                    return new PaginationModel<PostDetailVModel>
                    {
                        TotalRecords = 0,
                        Records = new List<PostDetailVModel>()
                    };
                }

                feedAuthorIds = new HashSet<string> { targetAuthorId };
            }

            var (totalRecords, posts) = await _postRepository.GetFriendsFeedAsync(
                currentUserId, feedAuthorIds, blockedUserIds, filter);

            var records = await MapPostsToDetailVModelsAsync(posts, currentUserId);

            return new PaginationModel<PostDetailVModel>
            {
                TotalRecords = totalRecords,
                Records = records
            };
        }

        public async Task<PaginationModel<PostDetailVModel>> GetUserPostsAsync(string targetUserId, PostFilterVModel filter)
        {
            var currentUserId = _currentUser.UserId;

            if (!string.IsNullOrEmpty(currentUserId) && currentUserId != targetUserId)
            {
                if (await _relationshipRepository.IsBlockedAsync(currentUserId, targetUserId))
                {
                    return new PaginationModel<PostDetailVModel> { TotalRecords = 0, Records = new List<PostDetailVModel>() };
                }
            }

            bool isSelf = currentUserId == targetUserId;
            bool isFriend = !string.IsNullOrEmpty(currentUserId) && !isSelf
                && await _relationshipRepository.IsFriendAsync(currentUserId, targetUserId);

            var (totalRecords, posts) = await _postRepository.GetUserPostsAsync(
                targetUserId, isSelf, isFriend, filter, currentUserId);
            var records = await MapPostsToDetailVModelsAsync(posts, currentUserId);

            return new PaginationModel<PostDetailVModel>
            {
                TotalRecords = totalRecords,
                Records = records
            };
        }

        public async Task<PaginationModel<PostDetailVModel>> GetPostsByHashtagAsync(string tag, PostFilterVModel filter)
        {
            var currentUserId = _currentUser.UserId;
            var normalizedTag = tag.TrimStart('#').ToLowerInvariant();

            var blockedUserIds = !string.IsNullOrEmpty(currentUserId)
                ? await _relationshipRepository.GetBlockedUserIdsAsync(currentUserId)
                : new List<string>();

            var (totalRecords, posts) = await _postRepository.GetPostsByHashtagAsync(
                normalizedTag, currentUserId, blockedUserIds, filter);

            var records = await MapPostsToDetailVModelsAsync(posts, currentUserId);

            return new PaginationModel<PostDetailVModel>
            {
                TotalRecords = totalRecords,
                Records = records
            };
        }

        #region Private Helpers

        private async Task<List<string>> ResolveValidRecipientIdsAsync(
            string currentUserId,
            IEnumerable<string>? requestedIds)
        {
            if (requestedIds == null) return new List<string>();

            var distinctRequested = requestedIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => id.Trim())
                .Where(id => !string.Equals(id, currentUserId, StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (distinctRequested.Count == 0) return new List<string>();

            var friendIds = new HashSet<string>(
                await _relationshipRepository.GetFriendIdsAsync(currentUserId),
                StringComparer.Ordinal);
            var blockedIds = new HashSet<string>(
                await _relationshipRepository.GetBlockedUserIdsAsync(currentUserId),
                StringComparer.Ordinal);

            return distinctRequested
                .Where(id => friendIds.Contains(id) && !blockedIds.Contains(id))
                .ToList();
        }

        private async Task<string?> ValidateExpenseInputsAsync(
            string currentUserId,
            bool isExpense,
            decimal? amount,
            long? expenseCategoryId)
        {
            if (!isExpense) return null;

            if (amount.HasValue && amount.Value < 0)
            {
                return "Số tiền chi tiêu không được âm.";
            }

            if (expenseCategoryId.HasValue)
            {
                var category = await _expenseRepository.GetCategoryByIdAsync(expenseCategoryId.Value);
                if (category == null || category.IsActive != true || (!category.IsDefault && category.UserId != currentUserId))
                {
                    return "Danh mục chi tiêu không tồn tại hoặc không thuộc về bạn.";
                }
            }

            return null;
        }

        private static List<string> ExtractHashtags(string? content)
        {
            if (string.IsNullOrWhiteSpace(content)) return new List<string>();
            var matches = Regex.Matches(content, @"#(\w+)");
            return matches
                .Select(m => m.Groups[1].Value.ToLowerInvariant())
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }

        private async Task ProcessHashtagsAsync(long postId, string? content)
        {
            var tags = ExtractHashtags(content);
            await AttachHashtagsAsync(postId, tags);
        }

        private async Task SyncPostHashtagsAsync(Post post, string? newContent)
        {
            var newTags = new HashSet<string>(ExtractHashtags(newContent), StringComparer.Ordinal);
            var existingTags = new HashSet<string>(StringComparer.Ordinal);
            var toRemove = new List<PostHashtag>();

            foreach (var ph in post.PostHashtags)
            {
                var tag = ph.Hashtag?.Tag?.ToLowerInvariant();
                if (tag != null && newTags.Contains(tag))
                {
                    existingTags.Add(tag);
                }
                else
                {
                    toRemove.Add(ph);
                    if (ph.Hashtag != null && ph.Hashtag.UsageCount > 0)
                    {
                        ph.Hashtag.UsageCount--;
                    }
                }
            }

            if (toRemove.Count > 0)
            {
                _postRepository.RemovePostHashtags(toRemove);
            }

            var toAdd = newTags.Where(t => !existingTags.Contains(t)).ToList();
            if (toAdd.Count > 0)
            {
                await AttachHashtagsAsync(post.Id, toAdd);
            }
        }

        private async Task AttachHashtagsAsync(long postId, IEnumerable<string> tags)
        {
            foreach (var tag in tags)
            {
                var hashtag = await _postRepository.GetHashtagByTagAsync(tag);
                if (hashtag == null)
                {
                    hashtag = new Hashtag
                    {
                        Tag = tag,
                        UsageCount = 1,
                        CreatedDate = DateTime.UtcNow,
                        IsActive = true
                    };
                    await _postRepository.AddHashtagAsync(hashtag);
                    await _unitOfWork.SaveChangesAsync();
                }
                else
                {
                    hashtag.UsageCount++;
                }

                await _postRepository.AddPostHashtagAsync(new PostHashtag
                {
                    PostId = postId,
                    HashtagId = hashtag.Id
                });
            }
        }

        private async Task<List<PostDetailVModel>> MapPostsToDetailVModelsAsync(List<Post> posts, string? currentUserId)
        {
            if (posts.Count == 0) return new List<PostDetailVModel>();

            var authorIds = posts.Select(p => p.UserId).Distinct().ToList();
            var postIds = posts.Select(p => p.Id).ToList();

            var authors = await _identityService.FindByIdsAsync(authorIds);
            var reactionSummaries = await _postRepository.GetReactionSummariesForPostsAsync(postIds, currentUserId);

            return posts.Select(post =>
            {
                authors.TryGetValue(post.UserId, out var author);
                reactionSummaries.TryGetValue(post.Id, out var summary);

                return PostMappings.EntityToDetailVModel(
                    post,
                    author,
                    currentUserId,
                    summary?.UserReaction,
                    summary?.TopReactions,
                    summary?.UserReactionEmoji,
                    summary?.TopReactionEmojis);
            }).ToList();
        }

        #endregion
    }
}
