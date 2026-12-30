using SL.Domain.Entities;
using SL.Domain.Enums;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.IServices;

namespace SL.Services.Services
{
    public class PostVisibilityService : IPostVisibilityService
    {
        private readonly IRelationshipRepository _relationshipRepository;
        private readonly IPostRepository _postRepository;

        public PostVisibilityService(
            IRelationshipRepository relationshipRepository,
            IPostRepository postRepository)
        {
            _relationshipRepository = relationshipRepository;
            _postRepository = postRepository;
        }

        public async Task<bool> CanViewPostAsync(Post post, string? viewerUserId)
        {
            if (post == null || post.IsActive != true)
            {
                return false;
            }

            // Personal Snap scope: group posts are isolated until Squad visibility is implemented
            if (post.GroupId != null)
            {
                return !string.IsNullOrEmpty(viewerUserId) && viewerUserId == post.UserId;
            }

            if (!string.IsNullOrEmpty(viewerUserId) && viewerUserId == post.UserId)
            {
                return true;
            }

            if (string.IsNullOrEmpty(viewerUserId))
            {
                return post.Privacy == PrivacyLevel.Public;
            }

            if (await _relationshipRepository.IsBlockedAsync(viewerUserId, post.UserId))
            {
                return false;
            }

            return post.Privacy switch
            {
                PrivacyLevel.Public => true,
                PrivacyLevel.Private => false,
                PrivacyLevel.Friends => await _relationshipRepository.IsFriendAsync(viewerUserId, post.UserId),
                PrivacyLevel.SpecificFriends => await _relationshipRepository.IsFriendAsync(viewerUserId, post.UserId)
                    && await IsPostRecipientAsync(post, viewerUserId),
                // Fail-closed for any unknown/future PrivacyLevel value
                _ => false
            };
        }

        private async Task<bool> IsPostRecipientAsync(Post post, string viewerUserId)
        {
            if (post.PostRecipients != null && post.PostRecipients.Count > 0)
            {
                return post.PostRecipients.Any(r => r.UserId == viewerUserId);
            }

            return await _postRepository.IsPostRecipientAsync(post.Id, viewerUserId);
        }
    }
}
