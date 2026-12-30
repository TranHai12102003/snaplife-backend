using Moq;
using SL.Domain.Common.Constants;
using SL.Domain.Entities;
using SL.Domain.Enums;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.VModels.Chat;
using SL.Services.Services;
using Xunit;

namespace SL.Tests.Services
{
    public class ChatServiceTests
    {
        private readonly Mock<IChatRepository> _chatRepoMock = new();
        private readonly Mock<IPostRepository> _postRepoMock = new();
        private readonly Mock<IFileRepository> _fileRepoMock = new();
        private readonly Mock<IRelationshipRepository> _relationshipRepoMock = new();
        private readonly Mock<IIdentityService> _identityMock = new();
        private readonly Mock<IUnitOfWork> _uowMock = new();
        private readonly Mock<ICurrentUserService> _currentUserMock = new();
        private readonly Mock<IChatRealtimeNotifier> _notifierMock = new();

        public ChatServiceTests()
        {
            _uowMock
                .Setup(x => x.ExecuteInTransactionAsync(It.IsAny<Func<Task>>(), It.IsAny<CancellationToken>()))
                .Returns<Func<Task>, CancellationToken>((action, _) => action());
        }

        private ChatService CreateSut() => new(
            _chatRepoMock.Object,
            _postRepoMock.Object,
            _fileRepoMock.Object,
            _relationshipRepoMock.Object,
            new PostVisibilityService(_relationshipRepoMock.Object, _postRepoMock.Object),
            _identityMock.Object,
            _uowMock.Object,
            _currentUserMock.Object,
            _notifierMock.Object);

        [Fact]
        public void BuildDirectKey_IsSymmetricRegardlessOfOrder()
        {
            var k1 = ChatService.BuildDirectKey("user-b", "user-a");
            var k2 = ChatService.BuildDirectKey("user-a", "user-b");

            Assert.Equal("user-a_user-b", k1);
            Assert.Equal(k1, k2);
        }

        [Fact]
        public async Task ReplyToPostAsync_CreatesDirectConversation_SavesSnapReply_AndNotifiesRealtime()
        {
            const string senderId = "user-a";
            const string authorId = "user-b";

            _currentUserMock.Setup(x => x.UserId).Returns(senderId);
            _relationshipRepoMock.Setup(x => x.IsBlockedAsync(senderId, authorId)).ReturnsAsync(false);
            _relationshipRepoMock.Setup(x => x.IsFriendAsync(senderId, authorId)).ReturnsAsync(true);

            var post = new Post
            {
                Id = 55,
                UserId = authorId,
                Content = "No tới chiều",
                Privacy = PrivacyLevel.Friends,
                IsExpense = true,
                Amount = 45000,
                Currency = "VND",
                FoodName = "Xôi chả ruốc",
                ShowAmountToFriends = false,
                IsActive = true,
                CreatedDate = DateTime.UtcNow.AddHours(-5),
                PostMedias = new List<PostMedia>
                {
                    new()
                    {
                        Id = 1,
                        PostId = 55,
                        FileId = 9,
                        DisplayOrder = 0,
                        IsActive = true,
                        File = new SysFile { Id = 9, FilePath = "/uploads/snaps/xoi.jpg", IsActive = true }
                    }
                }
            };

            _postRepoMock.Setup(x => x.GetActiveByIdWithDetailsAsync(55)).ReturnsAsync(post);
            _chatRepoMock.Setup(x => x.GetDirectConversationByKeyAsync("user-a_user-b", true))
                .ReturnsAsync((Conversation?)null);

            Conversation? capturedConversation = null;
            _chatRepoMock.Setup(x => x.AddConversationAsync(It.IsAny<Conversation>()))
                .Callback<Conversation>(c =>
                {
                    c.Id = 10;
                    capturedConversation = c;
                })
                .Returns(Task.CompletedTask);

            Message? capturedMessage = null;
            _chatRepoMock.Setup(x => x.AddMessageAsync(It.IsAny<Message>()))
                .Callback<Message>(m =>
                {
                    m.Id = 99;
                    capturedMessage = m;
                })
                .Returns(Task.CompletedTask);

            _identityMock.Setup(x => x.FindByIdsAsync(It.IsAny<IEnumerable<string>>()))
                .ReturnsAsync(new Dictionary<string, AppUser>
                {
                    [senderId] = new AppUser { Id = senderId, UserName = "an", FirstName = "An" },
                    [authorId] = new AppUser { Id = authorId, UserName = "mimicobi", FirstName = "Mimi", LastName = "Cobi" }
                });

            var sut = CreateSut();
            var result = await sut.ReplyToPostAsync(new ReplyPostRequest
            {
                PostId = 55,
                Content = "Ngon"
            });

            Assert.True(result.IsSuccess);
            var data = Assert.IsType<ReplyPostResponseVModel>(result.Data);
            Assert.Equal(10, data.ConversationId);
            Assert.Equal(99, data.Message.Id);
            Assert.Equal(MessageType.SnapReply, data.Message.MessageType);
            Assert.Equal("Ngon", data.Message.Content);
            Assert.True(data.Message.IsMine);

            Assert.NotNull(data.Message.RepliedPost);
            Assert.False(data.Message.RepliedPost!.IsUnavailable);
            Assert.Equal("/uploads/snaps/xoi.jpg", data.Message.RepliedPost.ThumbnailUrl);
            Assert.Equal("No tới chiều", data.Message.RepliedPost.Caption);
            Assert.False(data.Message.RepliedPost.IsExpense); // Personal expense hidden from non-owner
            Assert.Null(data.Message.RepliedPost.Amount);
            Assert.Null(data.Message.RepliedPost.FoodName);

            Assert.NotNull(capturedConversation);
            Assert.Equal(99, capturedConversation!.LastMessageId);
            Assert.Equal("Đã trả lời Snap: Ngon", capturedConversation.LastMessagePreview);
            Assert.NotNull(capturedMessage);

            _notifierMock.Verify(x => x.NotifyMessageSentAsync(
                senderId,
                It.Is<IReadOnlyCollection<string>>(r => r.Contains(authorId)),
                It.Is<ChatMessageVModel>(m => m.IsMine && m.RepliedPost!.Amount == null),
                It.Is<ChatMessageVModel>(m => !m.IsMine && m.RepliedPost!.Amount == 45000),
                It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task ReplyToPostAsync_WhenReplyingToOwnPost_ReturnsValidationError()
        {
            const string userId = "user-a";
            _currentUserMock.Setup(x => x.UserId).Returns(userId);
            _postRepoMock.Setup(x => x.GetActiveByIdWithDetailsAsync(55))
                .ReturnsAsync(new Post { Id = 55, UserId = userId, Privacy = PrivacyLevel.Friends, IsActive = true });

            var sut = CreateSut();
            var result = await sut.ReplyToPostAsync(new ReplyPostRequest { PostId = 55, Content = "Self reply" });

            Assert.False(result.IsSuccess);
            Assert.Equal(PermissionConstants.ErrorCodes.ValidationError, result.ErrorCode);
            _chatRepoMock.Verify(x => x.AddMessageAsync(It.IsAny<Message>()), Times.Never);
        }

        [Fact]
        public async Task ReplyToPostAsync_WhenNotFriend_ReturnsForbidden()
        {
            _currentUserMock.Setup(x => x.UserId).Returns("stranger");
            _postRepoMock.Setup(x => x.GetActiveByIdWithDetailsAsync(55))
                .ReturnsAsync(new Post { Id = 55, UserId = "author", Privacy = PrivacyLevel.Friends, IsActive = true });
            _relationshipRepoMock.Setup(x => x.IsBlockedAsync("stranger", "author")).ReturnsAsync(false);
            _relationshipRepoMock.Setup(x => x.IsFriendAsync("stranger", "author")).ReturnsAsync(false);

            var sut = CreateSut();
            var result = await sut.ReplyToPostAsync(new ReplyPostRequest { PostId = 55, Content = "Hi" });

            Assert.False(result.IsSuccess);
            Assert.Equal(PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission, result.ErrorCode);
        }

        [Fact]
        public async Task GetMessagesAsync_WhenRepliedPostDeletedOrPrivate_MarksSnapshotUnavailable_AndPreservesMessage()
        {
            const string viewerId = "user-a";
            const string otherId = "user-b";

            _currentUserMock.Setup(x => x.UserId).Returns(viewerId);
            _chatRepoMock.Setup(x => x.GetConversationByIdAsync(10, true))
                .ReturnsAsync(new Conversation
                {
                    Id = 10,
                    Type = ConversationType.Direct,
                    IsActive = true,
                    Participants = new List<ConversationParticipant>
                    {
                        new() { ConversationId = 10, UserId = viewerId, IsActive = true },
                        new() { ConversationId = 10, UserId = otherId, LastReadMessageId = 100, IsActive = true }
                    }
                });

            _relationshipRepoMock.Setup(x => x.IsBlockedAsync(viewerId, otherId)).ReturnsAsync(false);
            _relationshipRepoMock.Setup(x => x.IsFriendAsync(viewerId, otherId)).ReturnsAsync(false); // Unfriended later

            _identityMock.Setup(x => x.FindByIdAsync(otherId))
                .ReturnsAsync(new AppUser { Id = otherId, UserName = "b", IsActive = true });
            _identityMock.Setup(x => x.FindByIdsAsync(It.IsAny<IEnumerable<string>>()))
                .ReturnsAsync(new Dictionary<string, AppUser>
                {
                    [viewerId] = new AppUser { Id = viewerId, UserName = "a", IsActive = true },
                    [otherId] = new AppUser { Id = otherId, UserName = "b", IsActive = true }
                });

            _chatRepoMock.Setup(x => x.GetConversationMessagesAsync(10, null, 31))
                .ReturnsAsync(new List<Message>
                {
                    new()
                    {
                        Id = 100,
                        ConversationId = 10,
                        SenderId = viewerId,
                        Content = "Ngon",
                        MessageType = MessageType.SnapReply,
                        RepliedPostId = 55,
                        RepliedPost = new Post
                        {
                            Id = 55,
                            UserId = otherId,
                            Privacy = PrivacyLevel.Private, // Author changed post to Private
                            IsActive = true,
                            Content = "Secret caption"
                        },
                        CreatedDate = DateTime.UtcNow,
                        IsActive = true
                    }
                });

            var sut = CreateSut();
            var result = await sut.GetMessagesAsync(10, new MessageFilterVModel());

            Assert.True(result.IsSuccess);
            var payload = Assert.IsType<MessageListResponseVModel>(result.Data);
            Assert.False(payload.CanSendMessage); // Unfriended -> read-only history
            Assert.Equal(100, payload.OtherLastReadMessageId);
            var msg = Assert.Single(payload.Records);
            Assert.Equal("Ngon", msg.Content);
            Assert.NotNull(msg.RepliedPost);
            Assert.True(msg.RepliedPost!.IsUnavailable);
            Assert.Null(msg.RepliedPost.Caption);
            Assert.Null(msg.RepliedPost.ThumbnailUrl);
        }

        [Fact]
        public async Task SendMessageAsync_WhenUsingAnotherUsersFile_ReturnsForbidden()
        {
            const string senderId = "user-a";
            const string otherId = "user-b";

            _currentUserMock.Setup(x => x.UserId).Returns(senderId);
            _chatRepoMock.Setup(x => x.GetConversationByIdAsync(10, true))
                .ReturnsAsync(new Conversation
                {
                    Id = 10,
                    Type = ConversationType.Direct,
                    IsActive = true,
                    Participants = new List<ConversationParticipant>
                    {
                        new() { ConversationId = 10, UserId = senderId, IsActive = true },
                        new() { ConversationId = 10, UserId = otherId, IsActive = true }
                    }
                });

            _identityMock.Setup(x => x.FindByIdAsync(otherId))
                .ReturnsAsync(new AppUser { Id = otherId, IsActive = true });
            _relationshipRepoMock.Setup(x => x.IsBlockedAsync(senderId, otherId)).ReturnsAsync(false);
            _relationshipRepoMock.Setup(x => x.IsFriendAsync(senderId, otherId)).ReturnsAsync(true);
            _fileRepoMock.Setup(x => x.GetByIdAsync(777))
                .ReturnsAsync(new SysFile { Id = 777, CreatedBy = "someone-else", FilePath = "/uploads/x.jpg", IsActive = true });

            var sut = CreateSut();
            var result = await sut.SendMessageAsync(10, new SendMessageRequest { FileId = 777 });

            Assert.False(result.IsSuccess);
            Assert.Equal(PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission, result.ErrorCode);
        }

        [Fact]
        public async Task RecallMessageAsync_WhenSenderRecallsLatestMessage_UpdatesPreviewAndNotifies()
        {
            const string senderId = "user-a";
            const string otherId = "user-b";

            _currentUserMock.Setup(x => x.UserId).Returns(senderId);

            var conversation = new Conversation
            {
                Id = 10,
                LastMessageId = 200,
                LastMessagePreview = "Hello",
                Participants = new List<ConversationParticipant>
                {
                    new() { ConversationId = 10, UserId = senderId, IsActive = true },
                    new() { ConversationId = 10, UserId = otherId, IsActive = true }
                }
            };

            var message = new Message
            {
                Id = 200,
                ConversationId = 10,
                SenderId = senderId,
                Content = "Hello",
                IsRecalled = false,
                Conversation = conversation,
                IsActive = true
            };

            _chatRepoMock.Setup(x => x.GetMessageByIdAsync(200)).ReturnsAsync(message);

            var sut = CreateSut();
            var result = await sut.RecallMessageAsync(200);

            Assert.True(result.IsSuccess);
            Assert.True(message.IsRecalled);
            Assert.Null(message.Content);
            Assert.Equal("Tin nhắn đã được thu hồi", conversation.LastMessagePreview);

            _notifierMock.Verify(x => x.NotifyMessageRecalledAsync(
                10,
                200,
                It.Is<IReadOnlyCollection<string>>(ids => ids.Count == 2),
                It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task RecallMessageAsync_WhenNotSender_ReturnsForbidden()
        {
            _currentUserMock.Setup(x => x.UserId).Returns("intruder");
            _chatRepoMock.Setup(x => x.GetMessageByIdAsync(200))
                .ReturnsAsync(new Message
                {
                    Id = 200,
                    ConversationId = 10,
                    SenderId = "owner",
                    IsActive = true,
                    Conversation = new Conversation { Id = 10 }
                });

            var sut = CreateSut();
            var result = await sut.RecallMessageAsync(200);

            Assert.False(result.IsSuccess);
            Assert.Equal(PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission, result.ErrorCode);
        }

        [Fact]
        public async Task SendMessageAsync_WhenRecipientCannotViewSpecificFriendsRepliedPost_ReturnsForbidden()
        {
            const string senderId = "user-b";
            const string recipientId = "user-c";
            const string postAuthorId = "user-a";

            _currentUserMock.Setup(x => x.UserId).Returns(senderId);
            _chatRepoMock.Setup(x => x.GetConversationByIdAsync(25, true))
                .ReturnsAsync(new Conversation
                {
                    Id = 25,
                    Type = ConversationType.Direct,
                    IsActive = true,
                    Participants = new List<ConversationParticipant>
                    {
                        new() { ConversationId = 25, UserId = senderId, IsActive = true },
                        new() { ConversationId = 25, UserId = recipientId, IsActive = true }
                    }
                });

            // B and C are friends
            _relationshipRepoMock.Setup(x => x.IsBlockedAsync(senderId, recipientId)).ReturnsAsync(false);
            _relationshipRepoMock.Setup(x => x.IsFriendAsync(senderId, recipientId)).ReturnsAsync(true);

            // A's SpecificFriends post is visible ONLY to B, NOT to C
            _relationshipRepoMock.Setup(x => x.IsBlockedAsync(senderId, postAuthorId)).ReturnsAsync(false);
            _relationshipRepoMock.Setup(x => x.IsFriendAsync(senderId, postAuthorId)).ReturnsAsync(true);
            _relationshipRepoMock.Setup(x => x.IsBlockedAsync(recipientId, postAuthorId)).ReturnsAsync(false);
            _relationshipRepoMock.Setup(x => x.IsFriendAsync(recipientId, postAuthorId)).ReturnsAsync(true);

            _postRepoMock.Setup(x => x.GetActiveByIdWithDetailsAsync(77))
                .ReturnsAsync(new Post
                {
                    Id = 77,
                    UserId = postAuthorId,
                    Privacy = PrivacyLevel.SpecificFriends,
                    IsActive = true,
                    PostRecipients = new List<PostRecipient>
                    {
                        new() { PostId = 77, UserId = senderId }
                    }
                });

            var sut = CreateSut();
            var result = await sut.SendMessageAsync(25, new SendMessageRequest
            {
                Content = "Xem ảnh của A nè",
                RepliedPostId = 77
            });

            Assert.False(result.IsSuccess);
            Assert.Equal(PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission, result.ErrorCode);
            _chatRepoMock.Verify(x => x.AddMessageAsync(It.IsAny<Message>()), Times.Never);
        }
    }
}
