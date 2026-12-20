using SL.Domain.Common.Models;
using SL.Domain.VModels.Chat;

namespace SL.Domain.IServices
{
    public interface IChatService
    {
        Task<ResponseResult> GetConversationsAsync(ConversationFilterVModel filter);
        Task<ResponseResult> GetOrCreateDirectConversationAsync(string targetUserId);
        Task<ResponseResult> ReplyToPostAsync(ReplyPostRequest request);
        Task<ResponseResult> GetMessagesAsync(long conversationId, MessageFilterVModel filter);
        Task<ResponseResult> SendMessageAsync(long conversationId, SendMessageRequest request);
        Task<ResponseResult> MarkAsReadAsync(long conversationId);
        Task<ResponseResult> RecallMessageAsync(long messageId);
    }
}
