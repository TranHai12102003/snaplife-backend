using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Entities;
using SL.Domain.Enums;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices;
using SL.Domain.VModels.Chat;
using SL.Domain.VModels.User;

namespace SL.Services.Services
{
    public class ChatService : IChatService
    {
        private const int MaxContentLength = 2000;
        private const int MaxPreviewLength = 120;

        private readonly IChatRepository _chatRepository;
        private readonly IPostRepository _postRepository;
        private readonly IFileRepository _fileRepository;
        private readonly IRelationshipRepository _relationshipRepository;
        private readonly IIdentityService _identityService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IChatRealtimeNotifier _realtimeNotifier;

        public ChatService(
            IChatRepository chatRepository,
            IPostRepository postRepository,
            IFileRepository fileRepository,
            IRelationshipRepository relationshipRepository,
            IIdentityService identityService,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IChatRealtimeNotifier realtimeNotifier)
        {
            _chatRepository = chatRepository;
            _postRepository = postRepository;
            _fileRepository = fileRepository;
            _relationshipRepository = relationshipRepository;
            _identityService = identityService;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _realtimeNotifier = realtimeNotifier;
        }

        public static string BuildDirectKey(string userIdA, string userIdB)
        {
            return string.CompareOrdinal(userIdA, userIdB) < 0
                ? $"{userIdA}_{userIdB}"
                : $"{userIdB}_{userIdA}";
        }

        public async Task<ResponseResult> GetConversationsAsync(ConversationFilterVModel filter)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated, PermissionConstants.ErrorCodes.Unauthenticated);
            }

            var pageNumber = Math.Max(1, filter.PageNumber);
            var pageSize = Math.Clamp(filter.PageSize, 1, 50);

            var conversations = await _chatRepository.GetUserConversationsAsync(currentUserId, pageNumber, pageSize);
            var totalRecords = await _chatRepository.CountUserConversationsAsync(currentUserId);
            var blockedList = await _relationshipRepository.GetBlockedUserIdsAsync(currentUserId);
            var totalUnread = await _chatRepository.GetTotalUnreadCountForUserAsync(currentUserId, blockedList);

            if (conversations.Count == 0)
            {
                return new SuccessResponseResult(new ConversationListResponseVModel
                {
                    TotalRecords = 0,
                    TotalUnreadCount = 0,
                    Records = new List<ConversationSummaryVModel>()
                });
            }

            var conversationIds = conversations.Select(c => c.Id).ToList();
            var unreadMap = await _chatRepository.GetUnreadCountsForUserAsync(currentUserId, conversationIds);
            var blockedIds = new HashSet<string>(blockedList);
            var friendIds = new HashSet<string>(await _relationshipRepository.GetFriendIdsAsync(currentUserId));

            var otherUserIds = conversations
                .Select(c => c.Participants.FirstOrDefault(p => p.UserId != currentUserId)?.UserId)
                .Where(id => !string.IsNullOrEmpty(id))
                .Select(id => id!)
                .Distinct()
                .ToList();

            var usersMap = await _identityService.FindByIdsAsync(otherUserIds);

            var summaries = new List<ConversationSummaryVModel>(conversations.Count);
            var search = filter.SearchString?.Trim();

            foreach (var conv in conversations)
            {
                var otherParticipant = conv.Participants.FirstOrDefault(p => p.UserId != currentUserId);
                if (otherParticipant != null && blockedIds.Contains(otherParticipant.UserId))
                {
                    continue;
                }

                UserSummaryVModel? otherUserVm = null;
                if (otherParticipant != null && usersMap.TryGetValue(otherParticipant.UserId, out var appUser))
                {
                    otherUserVm = MapUserSummary(appUser, friendIds.Contains(appUser.Id));
                }

                if (!string.IsNullOrWhiteSpace(search))
                {
                    var matchName = otherUserVm?.FullName?.Contains(search, StringComparison.OrdinalIgnoreCase) == true;
                    var matchUserName = otherUserVm?.UserName?.Contains(search, StringComparison.OrdinalIgnoreCase) == true;
                    var matchPreview = conv.LastMessagePreview?.Contains(search, StringComparison.OrdinalIgnoreCase) == true;
                    if (!matchName && !matchUserName && !matchPreview)
                    {
                        continue;
                    }
                }

                unreadMap.TryGetValue(conv.Id, out var unreadCount);

                summaries.Add(new ConversationSummaryVModel
                {
                    Id = conv.Id,
                    Type = conv.Type,
                    GroupId = conv.GroupId,
                    OtherUser = otherUserVm,
                    LastMessageId = conv.LastMessageId,
                    LastMessagePreview = conv.LastMessagePreview,
                    LastMessageAt = conv.LastMessageAt ?? conv.CreatedDate,
                    LastSenderId = conv.LastSenderId,
                    IsLastMessageMine = conv.LastSenderId == currentUserId,
                    UnreadCount = unreadCount,
                    OtherLastReadMessageId = otherParticipant?.LastReadMessageId
                });
            }

            return new SuccessResponseResult(new ConversationListResponseVModel
            {
                TotalRecords = string.IsNullOrWhiteSpace(search) ? totalRecords : summaries.Count,
                TotalUnreadCount = totalUnread,
                Records = summaries
            });
        }

        public async Task<ResponseResult> GetOrCreateDirectConversationAsync(string targetUserId)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated, PermissionConstants.ErrorCodes.Unauthenticated);
            }

            if (string.IsNullOrWhiteSpace(targetUserId) || targetUserId == currentUserId)
            {
                return new ErrorResponseResult("Không thể tạo cuộc trò chuyện với chính mình.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var targetUser = await _identityService.FindByIdAsync(targetUserId);
            if (targetUser == null || targetUser.IsActive != true)
            {
                return new ErrorResponseResult("Người dùng không tồn tại hoặc đã bị khóa.", PermissionConstants.ErrorCodes.NotFound);
            }

            if (await _relationshipRepository.IsBlockedAsync(currentUserId, targetUserId))
            {
                return new ErrorResponseResult("Không thể nhắn tin với người dùng này.", PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
            }

            if (!await _relationshipRepository.IsFriendAsync(currentUserId, targetUserId))
            {
                return new ErrorResponseResult("Chỉ bạn bè mới có thể bắt đầu cuộc trò chuyện 1-1.", PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
            }

            var conversation = await GetOrCreateDirectConversationInternalAsync(currentUserId, targetUserId);
            var unreadMap = await _chatRepository.GetUnreadCountsForUserAsync(currentUserId, new[] { conversation.Id });
            unreadMap.TryGetValue(conversation.Id, out var unreadCount);

            var otherParticipant = conversation.Participants.FirstOrDefault(p => p.UserId == targetUserId);

            return new SuccessResponseResult(new ConversationSummaryVModel
            {
                Id = conversation.Id,
                Type = conversation.Type,
                GroupId = conversation.GroupId,
                OtherUser = MapUserSummary(targetUser, isFriend: true),
                LastMessageId = conversation.LastMessageId,
                LastMessagePreview = conversation.LastMessagePreview,
                LastMessageAt = conversation.LastMessageAt ?? conversation.CreatedDate,
                LastSenderId = conversation.LastSenderId,
                IsLastMessageMine = conversation.LastSenderId == currentUserId,
                UnreadCount = unreadCount,
                OtherLastReadMessageId = otherParticipant?.LastReadMessageId
            });
        }

        public async Task<ResponseResult> ReplyToPostAsync(ReplyPostRequest request)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated, PermissionConstants.ErrorCodes.Unauthenticated);
            }

            if (request.PostId <= 0)
            {
                return new ErrorResponseResult("Bài Snap không hợp lệ.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var trimmedContent = request.Content?.Trim();
            if (string.IsNullOrWhiteSpace(trimmedContent))
            {
                return new ErrorResponseResult("Nội dung tin nhắn không được để trống.", PermissionConstants.ErrorCodes.ValidationError);
            }

            if (trimmedContent.Length > MaxContentLength)
            {
                return new ErrorResponseResult($"Tin nhắn tối đa {MaxContentLength} ký tự.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var post = await _postRepository.GetActiveByIdWithDetailsAsync(request.PostId);
            if (post == null)
            {
                return new ErrorResponseResult("Không tìm thấy bài Snap.", PermissionConstants.ErrorCodes.NotFound);
            }

            if (post.UserId == currentUserId)
            {
                return new ErrorResponseResult("Bạn không thể gửi tin nhắn trả lời bài Snap của chính mình.", PermissionConstants.ErrorCodes.ValidationError);
            }

            if (!await CanViewPostAsync(post, currentUserId))
            {
                return new ErrorResponseResult("Bạn không có quyền xem hoặc trả lời bài Snap này.", PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
            }

            if (!await _relationshipRepository.IsFriendAsync(currentUserId, post.UserId))
            {
                return new ErrorResponseResult("Chỉ bạn bè mới có thể gửi tin nhắn phản hồi khoảnh khắc.", PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
            }

            var receiverId = post.UserId;
            var now = DateTime.UtcNow;
            Conversation? conversation = null;
            Message? createdMessage = null;

            await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                conversation = await EnsureDirectConversationInTransactionAsync(currentUserId, receiverId, now);

                createdMessage = new Message
                {
                    ConversationId = conversation.Id,
                    SenderId = currentUserId,
                    Content = trimmedContent,
                    MessageType = MessageType.SnapReply,
                    RepliedPostId = post.Id,
                    IsRecalled = false,
                    CreatedDate = now,
                    CreatedBy = currentUserId,
                    IsActive = true
                };

                await _chatRepository.AddMessageAsync(createdMessage);
                await _unitOfWork.SaveChangesAsync();

                conversation.LastMessageId = createdMessage.Id;
                conversation.LastMessagePreview = BuildPreview(MessageType.SnapReply, trimmedContent);
                conversation.LastMessageAt = now;
                conversation.LastSenderId = currentUserId;
                conversation.UpdatedDate = now;
                conversation.UpdatedBy = currentUserId;

                var senderParticipant = conversation.Participants.FirstOrDefault(p => p.UserId == currentUserId);
                if (senderParticipant != null)
                {
                    senderParticipant.LastReadMessageId = createdMessage.Id;
                    senderParticipant.LastReadAt = now;
                }

                await _unitOfWork.SaveChangesAsync();
            });

            createdMessage!.RepliedPost = post;

            var usersMap = await _identityService.FindByIdsAsync(new[] { currentUserId, receiverId });
            var messageForSender = MapMessage(createdMessage, currentUserId, usersMap);
            var messageForRecipient = MapMessage(createdMessage, receiverId, usersMap);

            await _realtimeNotifier.NotifyMessageSentAsync(
                currentUserId,
                new[] { receiverId },
                messageForSender,
                messageForRecipient);

            return new SuccessResponseResult(
                new ReplyPostResponseVModel
                {
                    ConversationId = conversation!.Id,
                    Message = messageForSender
                },
                "Đã gửi tin nhắn trả lời khoảnh khắc.");
        }

        public async Task<ResponseResult> GetMessagesAsync(long conversationId, MessageFilterVModel filter)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated, PermissionConstants.ErrorCodes.Unauthenticated);
            }

            var conversation = await _chatRepository.GetConversationByIdAsync(conversationId, includeParticipants: true);
            if (conversation == null)
            {
                return new ErrorResponseResult("Không tìm thấy cuộc trò chuyện.", PermissionConstants.ErrorCodes.NotFound);
            }

            var myParticipant = conversation.Participants.FirstOrDefault(p => p.UserId == currentUserId);
            if (myParticipant == null)
            {
                return new ErrorResponseResult("Bạn không thuộc cuộc trò chuyện này.", PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
            }

            var otherParticipant = conversation.Participants.FirstOrDefault(p => p.UserId != currentUserId);
            bool canSendMessage = true;
            UserSummaryVModel? otherUserVm = null;

            if (conversation.Type == ConversationType.Direct && otherParticipant != null)
            {
                var isBlocked = await _relationshipRepository.IsBlockedAsync(currentUserId, otherParticipant.UserId);
                var isFriend = !isBlocked && await _relationshipRepository.IsFriendAsync(currentUserId, otherParticipant.UserId);
                canSendMessage = isFriend;

                var otherAppUser = await _identityService.FindByIdAsync(otherParticipant.UserId);
                if (otherAppUser != null)
                {
                    otherUserVm = MapUserSummary(otherAppUser, isFriend);
                    if (otherAppUser.IsActive != true)
                    {
                        canSendMessage = false;
                    }
                }
            }

            var pageSize = Math.Clamp(filter.PageSize, 1, 50);
            var fetched = await _chatRepository.GetConversationMessagesAsync(conversationId, filter.BeforeMessageId, pageSize + 1);
            var hasMore = fetched.Count > pageSize;
            if (hasMore)
            {
                fetched = fetched.Take(pageSize).ToList();
            }

            // Return in chronological order (oldest -> newest) for chat timeline rendering
            fetched.Reverse();

            var userIds = fetched
                .SelectMany(m => new[] { m.SenderId, m.RepliedPost?.UserId })
                .Where(id => !string.IsNullOrEmpty(id))
                .Select(id => id!)
                .Distinct()
                .ToList();

            var usersMap = userIds.Count > 0
                ? await _identityService.FindByIdsAsync(userIds)
                : new Dictionary<string, AppUser>();

            var mapped = fetched.Select(m => MapMessage(m, currentUserId, usersMap)).ToList();

            return new SuccessResponseResult(new MessageListResponseVModel
            {
                ConversationId = conversation.Id,
                OtherUser = otherUserVm,
                OtherLastReadMessageId = otherParticipant?.LastReadMessageId,
                CanSendMessage = canSendMessage,
                HasMore = hasMore,
                Records = mapped
            });
        }

        public async Task<ResponseResult> SendMessageAsync(long conversationId, SendMessageRequest request)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated, PermissionConstants.ErrorCodes.Unauthenticated);
            }

            var trimmedContent = request.Content?.Trim();
            if (string.IsNullOrWhiteSpace(trimmedContent) && !request.FileId.HasValue)
            {
                return new ErrorResponseResult("Vui lòng nhập nội dung hoặc đính kèm hình ảnh.", PermissionConstants.ErrorCodes.ValidationError);
            }

            if (trimmedContent != null && trimmedContent.Length > MaxContentLength)
            {
                return new ErrorResponseResult($"Tin nhắn tối đa {MaxContentLength} ký tự.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var conversation = await _chatRepository.GetConversationByIdAsync(conversationId, includeParticipants: true);
            if (conversation == null)
            {
                return new ErrorResponseResult("Không tìm thấy cuộc trò chuyện.", PermissionConstants.ErrorCodes.NotFound);
            }

            var senderParticipant = conversation.Participants.FirstOrDefault(p => p.UserId == currentUserId);
            if (senderParticipant == null)
            {
                return new ErrorResponseResult("Bạn không thuộc cuộc trò chuyện này.", PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
            }

            var recipientIds = conversation.Participants
                .Where(p => p.UserId != currentUserId)
                .Select(p => p.UserId)
                .ToList();

            if (conversation.Type == ConversationType.Direct && recipientIds.Count == 1)
            {
                var targetId = recipientIds[0];
                var targetUser = await _identityService.FindByIdAsync(targetId);
                if (targetUser == null || targetUser.IsActive != true)
                {
                    return new ErrorResponseResult("Tài khoản người nhận không còn hoạt động.", PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
                }

                if (await _relationshipRepository.IsBlockedAsync(currentUserId, targetId))
                {
                    return new ErrorResponseResult("Không thể gửi tin nhắn cho người dùng này.", PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
                }

                if (!await _relationshipRepository.IsFriendAsync(currentUserId, targetId))
                {
                    return new ErrorResponseResult("Chỉ bạn bè mới có thể gửi tin nhắn cho nhau.", PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
                }
            }

            SysFile? attachedFile = null;
            if (request.FileId.HasValue)
            {
                attachedFile = await _fileRepository.GetByIdAsync(request.FileId.Value);
                if (attachedFile == null || attachedFile.IsActive != true)
                {
                    return new ErrorResponseResult("Tệp đính kèm không tồn tại.", PermissionConstants.ErrorCodes.NotFound);
                }

                if (!string.IsNullOrEmpty(attachedFile.CreatedBy) &&
                    !string.Equals(attachedFile.CreatedBy, currentUserId, StringComparison.Ordinal))
                {
                    return new ErrorResponseResult("Bạn không có quyền sử dụng tệp đính kèm này.", PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
                }
            }

            Post? repliedPost = null;
            if (request.RepliedPostId.HasValue)
            {
                repliedPost = await _postRepository.GetActiveByIdWithDetailsAsync(request.RepliedPostId.Value);
                if (repliedPost == null || !await CanViewPostAsync(repliedPost, currentUserId))
                {
                    return new ErrorResponseResult("Không thể đính kèm bài Snap này.", PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
                }
            }

            var messageType = repliedPost != null
                ? MessageType.SnapReply
                : (attachedFile != null && string.IsNullOrWhiteSpace(trimmedContent) ? MessageType.Image : MessageType.Text);

            var now = DateTime.UtcNow;
            Message? createdMessage = null;

            await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                createdMessage = new Message
                {
                    ConversationId = conversation.Id,
                    SenderId = currentUserId,
                    Content = string.IsNullOrWhiteSpace(trimmedContent) ? null : trimmedContent,
                    MessageType = messageType,
                    RepliedPostId = repliedPost?.Id,
                    FileId = attachedFile?.Id,
                    IsRecalled = false,
                    CreatedDate = now,
                    CreatedBy = currentUserId,
                    IsActive = true
                };

                await _chatRepository.AddMessageAsync(createdMessage);
                await _unitOfWork.SaveChangesAsync();

                conversation.LastMessageId = createdMessage.Id;
                conversation.LastMessagePreview = BuildPreview(messageType, trimmedContent);
                conversation.LastMessageAt = now;
                conversation.LastSenderId = currentUserId;
                conversation.UpdatedDate = now;
                conversation.UpdatedBy = currentUserId;

                senderParticipant.LastReadMessageId = createdMessage.Id;
                senderParticipant.LastReadAt = now;

                await _unitOfWork.SaveChangesAsync();
            });

            createdMessage!.File = attachedFile;
            createdMessage.RepliedPost = repliedPost;

            var lookupUserIds = new HashSet<string> { currentUserId };
            if (repliedPost != null) lookupUserIds.Add(repliedPost.UserId);
            foreach (var rid in recipientIds) lookupUserIds.Add(rid);

            var usersMap = await _identityService.FindByIdsAsync(lookupUserIds);
            var messageForSender = MapMessage(createdMessage, currentUserId, usersMap);
            var primaryRecipient = recipientIds.FirstOrDefault() ?? string.Empty;
            var messageForRecipients = MapMessage(createdMessage, primaryRecipient, usersMap);

            await _realtimeNotifier.NotifyMessageSentAsync(
                currentUserId,
                recipientIds,
                messageForSender,
                messageForRecipients);

            return new SuccessResponseResult(messageForSender, "Gửi tin nhắn thành công.");
        }

        public async Task<ResponseResult> MarkAsReadAsync(long conversationId)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated, PermissionConstants.ErrorCodes.Unauthenticated);
            }

            var conversation = await _chatRepository.GetConversationByIdAsync(conversationId, includeParticipants: true);
            if (conversation == null)
            {
                return new ErrorResponseResult("Không tìm thấy cuộc trò chuyện.", PermissionConstants.ErrorCodes.NotFound);
            }

            var participant = conversation.Participants.FirstOrDefault(p => p.UserId == currentUserId);
            if (participant == null)
            {
                return new ErrorResponseResult("Bạn không thuộc cuộc trò chuyện này.", PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
            }

            var latestMessageId = conversation.LastMessageId;
            if (latestMessageId.HasValue &&
                (participant.LastReadMessageId == null || participant.LastReadMessageId < latestMessageId.Value))
            {
                var now = DateTime.UtcNow;
                participant.LastReadMessageId = latestMessageId.Value;
                participant.LastReadAt = now;
                await _unitOfWork.SaveChangesAsync();

                var otherIds = conversation.Participants
                    .Where(p => p.UserId != currentUserId)
                    .Select(p => p.UserId)
                    .ToList();

                await _realtimeNotifier.NotifyMessagesReadAsync(
                    conversation.Id,
                    currentUserId,
                    latestMessageId.Value,
                    now,
                    otherIds);
            }

            return new SuccessResponseResult(new
            {
                ConversationId = conversation.Id,
                LastReadMessageId = participant.LastReadMessageId
            });
        }

        public async Task<ResponseResult> RecallMessageAsync(long messageId)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated, PermissionConstants.ErrorCodes.Unauthenticated);
            }

            var message = await _chatRepository.GetMessageByIdAsync(messageId);
            if (message == null)
            {
                return new ErrorResponseResult("Không tìm thấy tin nhắn.", PermissionConstants.ErrorCodes.NotFound);
            }

            if (message.SenderId != currentUserId)
            {
                return new ErrorResponseResult("Bạn chỉ có thể thu hồi tin nhắn của chính mình.", PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
            }

            if (message.IsRecalled)
            {
                return new SuccessResponseResult("Tin nhắn đã được thu hồi.");
            }

            var now = DateTime.UtcNow;
            message.IsRecalled = true;
            message.Content = null;
            message.UpdatedDate = now;
            message.UpdatedBy = currentUserId;

            if (message.Conversation.LastMessageId == message.Id)
            {
                message.Conversation.LastMessagePreview = "Tin nhắn đã được thu hồi";
                message.Conversation.UpdatedDate = now;
                message.Conversation.UpdatedBy = currentUserId;
            }

            await _unitOfWork.SaveChangesAsync();

            var participantIds = message.Conversation.Participants
                .Select(p => p.UserId)
                .ToList();

            await _realtimeNotifier.NotifyMessageRecalledAsync(
                message.ConversationId,
                message.Id,
                participantIds);

            return new SuccessResponseResult(new { MessageId = message.Id }, "Đã thu hồi tin nhắn.");
        }

        #region Private Helpers

        private async Task<Conversation> GetOrCreateDirectConversationInternalAsync(string userA, string userB)
        {
            var directKey = BuildDirectKey(userA, userB);
            var existing = await _chatRepository.GetDirectConversationByKeyAsync(directKey, includeParticipants: true);
            if (existing != null)
            {
                return existing;
            }

            var now = DateTime.UtcNow;
            Conversation? created = null;

            await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                created = await EnsureDirectConversationInTransactionAsync(userA, userB, now);
            });

            return created!;
        }

        private async Task<Conversation> EnsureDirectConversationInTransactionAsync(string userA, string userB, DateTime now)
        {
            var directKey = BuildDirectKey(userA, userB);
            var existing = await _chatRepository.GetDirectConversationByKeyAsync(directKey, includeParticipants: true);
            if (existing != null)
            {
                return existing;
            }

            var conversation = new Conversation
            {
                Type = ConversationType.Direct,
                DirectKey = directKey,
                CreatedDate = now,
                CreatedBy = userA,
                IsActive = true,
                Participants = new List<ConversationParticipant>
                {
                    new()
                    {
                        UserId = userA,
                        JoinedAt = now,
                        CreatedDate = now,
                        CreatedBy = userA,
                        IsActive = true
                    },
                    new()
                    {
                        UserId = userB,
                        JoinedAt = now,
                        CreatedDate = now,
                        CreatedBy = userA,
                        IsActive = true
                    }
                }
            };

            await _chatRepository.AddConversationAsync(conversation);
            await _unitOfWork.SaveChangesAsync();
            return conversation;
        }

        private async Task<bool> CanViewPostAsync(Post post, string viewerId)
        {
            if (post.GroupId != null)
            {
                return false;
            }

            if (post.UserId == viewerId)
            {
                return true;
            }

            if (await _relationshipRepository.IsBlockedAsync(viewerId, post.UserId))
            {
                return false;
            }

            if (post.Privacy == PrivacyLevel.Private)
            {
                return false;
            }

            if (post.Privacy == PrivacyLevel.Friends)
            {
                return await _relationshipRepository.IsFriendAsync(viewerId, post.UserId);
            }

            if (post.Privacy == PrivacyLevel.SpecificFriends)
            {
                return await _relationshipRepository.IsFriendAsync(viewerId, post.UserId)
                    && post.PostRecipients.Any(r => r.UserId == viewerId);
            }

            return true;
        }

        private static string BuildPreview(MessageType type, string? content)
        {
            var trimmed = content?.Trim();
            string raw = type switch
            {
                MessageType.SnapReply => string.IsNullOrEmpty(trimmed) ? "Đã trả lời một khoảnh khắc" : $"Đã trả lời Snap: {trimmed}",
                MessageType.Image => string.IsNullOrEmpty(trimmed) ? "Đã gửi một hình ảnh" : trimmed,
                _ => trimmed ?? string.Empty
            };

            return raw.Length <= MaxPreviewLength ? raw : raw[..(MaxPreviewLength - 1)] + "…";
        }

        private static UserSummaryVModel MapUserSummary(AppUser user, bool isFriend)
        {
            return new UserSummaryVModel
            {
                Id = user.Id,
                UserName = user.UserName,
                FullName = user.FullName,
                AvatarUrl = user.AvatarUrl,
                Bio = user.Bio,
                IsVerified = user.IsVerified,
                IsFriend = isFriend
            };
        }

        private static ChatMessageVModel MapMessage(
            Message message,
            string viewerUserId,
            Dictionary<string, AppUser> usersMap)
        {
            usersMap.TryGetValue(message.SenderId, out var sender);

            if (message.IsRecalled)
            {
                return new ChatMessageVModel
                {
                    Id = message.Id,
                    ConversationId = message.ConversationId,
                    SenderId = message.SenderId,
                    SenderName = sender?.FullName ?? sender?.UserName,
                    SenderAvatarUrl = sender?.AvatarUrl,
                    IsMine = message.SenderId == viewerUserId,
                    MessageType = message.MessageType,
                    Content = null,
                    FileId = null,
                    MediaUrl = null,
                    IsRecalled = true,
                    CreatedDate = message.CreatedDate ?? DateTime.UtcNow,
                    RepliedPost = null
                };
            }

            RepliedPostSnapshotVModel? repliedPostVm = null;
            if (message.RepliedPostId.HasValue)
            {
                var post = message.RepliedPost;
                var isUnavailable = post == null
                    || post.IsActive != true
                    || (post.Privacy == PrivacyLevel.Private && post.UserId != viewerUserId);

                if (isUnavailable)
                {
                    repliedPostVm = new RepliedPostSnapshotVModel
                    {
                        PostId = message.RepliedPostId.Value,
                        IsUnavailable = true
                    };
                }
                else
                {
                    usersMap.TryGetValue(post!.UserId, out var postAuthor);
                    var firstMediaPath = post.PostMedias
                        .Where(pm => pm.IsActive == true)
                        .OrderBy(pm => pm.DisplayOrder)
                        .Select(pm => pm.File?.FilePath)
                        .FirstOrDefault(fp => !string.IsNullOrEmpty(fp));

                    var isPostOwner = !string.IsNullOrEmpty(viewerUserId) && post.UserId == viewerUserId;
                    var showOwnerExpense = isPostOwner && post.IsExpense;

                    repliedPostVm = new RepliedPostSnapshotVModel
                    {
                        PostId = post.Id,
                        IsUnavailable = false,
                        ThumbnailUrl = firstMediaPath,
                        Caption = post.Content,
                        AuthorId = post.UserId,
                        AuthorName = postAuthor?.FullName ?? postAuthor?.UserName,
                        AuthorUserName = postAuthor?.UserName,
                        AuthorAvatarUrl = postAuthor?.AvatarUrl,
                        PostCreatedDate = post.CreatedDate,
                        IsExpense = showOwnerExpense,
                        FoodName = showOwnerExpense ? (post.FoodName ?? post.ExpenseCategory?.Name) : null,
                        Amount = showOwnerExpense ? post.Amount : null,
                        Currency = showOwnerExpense ? post.Currency : null
                    };
                }
            }

            return new ChatMessageVModel
            {
                Id = message.Id,
                ConversationId = message.ConversationId,
                SenderId = message.SenderId,
                SenderName = sender?.FullName ?? sender?.UserName,
                SenderAvatarUrl = sender?.AvatarUrl,
                IsMine = message.SenderId == viewerUserId,
                MessageType = message.MessageType,
                Content = message.Content,
                FileId = message.FileId,
                MediaUrl = message.File?.FilePath,
                IsRecalled = false,
                CreatedDate = message.CreatedDate ?? DateTime.UtcNow,
                RepliedPost = repliedPostVm
            };
        }

        #endregion
    }
}
