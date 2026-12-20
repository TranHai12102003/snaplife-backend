using SL.Domain.Common.Models;
using SL.Domain.Enums;
using SL.Domain.VModels.User;

namespace SL.Domain.VModels.Chat
{
    public class ReplyPostRequest
    {
        public long PostId { get; set; }
        public string Content { get; set; } = string.Empty;
    }

    public class SendMessageRequest
    {
        public string? Content { get; set; }
        public long? FileId { get; set; }
        public long? RepliedPostId { get; set; }
    }

    public class ConversationFilterVModel : BaseFilterParams
    {
    }

    public class MessageFilterVModel
    {
        public long? BeforeMessageId { get; set; }
        public int PageSize { get; set; } = 30;
    }

    public class RepliedPostSnapshotVModel
    {
        public long PostId { get; set; }
        public bool IsUnavailable { get; set; }
        public string? ThumbnailUrl { get; set; }
        public string? Caption { get; set; }
        public string? AuthorId { get; set; }
        public string? AuthorName { get; set; }
        public string? AuthorUserName { get; set; }
        public string? AuthorAvatarUrl { get; set; }
        public DateTime? PostCreatedDate { get; set; }
        public bool IsExpense { get; set; }
        public string? FoodName { get; set; }
        public decimal? Amount { get; set; }
        public string? Currency { get; set; }
    }

    public class ChatMessageVModel
    {
        public long Id { get; set; }
        public long ConversationId { get; set; }
        public string SenderId { get; set; } = null!;
        public string? SenderName { get; set; }
        public string? SenderAvatarUrl { get; set; }
        public bool IsMine { get; set; }
        public MessageType MessageType { get; set; }
        public string? Content { get; set; }
        public long? FileId { get; set; }
        public string? MediaUrl { get; set; }
        public bool IsRecalled { get; set; }
        public DateTime CreatedDate { get; set; }
        public RepliedPostSnapshotVModel? RepliedPost { get; set; }
    }

    public class ConversationSummaryVModel
    {
        public long Id { get; set; }
        public ConversationType Type { get; set; }
        public long? GroupId { get; set; }
        public UserSummaryVModel? OtherUser { get; set; }
        public long? LastMessageId { get; set; }
        public string? LastMessagePreview { get; set; }
        public DateTime? LastMessageAt { get; set; }
        public string? LastSenderId { get; set; }
        public bool IsLastMessageMine { get; set; }
        public int UnreadCount { get; set; }
        public long? OtherLastReadMessageId { get; set; }
    }

    public class ConversationListResponseVModel
    {
        public long TotalRecords { get; set; }
        public int TotalUnreadCount { get; set; }
        public List<ConversationSummaryVModel> Records { get; set; } = new();
    }

    public class MessageListResponseVModel
    {
        public long ConversationId { get; set; }
        public UserSummaryVModel? OtherUser { get; set; }
        public long? OtherLastReadMessageId { get; set; }
        public bool CanSendMessage { get; set; } = true;
        public bool HasMore { get; set; }
        public List<ChatMessageVModel> Records { get; set; } = new();
    }

    public class ReplyPostResponseVModel
    {
        public long ConversationId { get; set; }
        public ChatMessageVModel Message { get; set; } = null!;
    }
}
