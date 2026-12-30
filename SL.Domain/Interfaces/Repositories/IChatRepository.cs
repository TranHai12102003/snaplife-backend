using SL.Domain.Entities;

namespace SL.Domain.Interfaces.Repositories
{
    public interface IChatRepository
    {
        Task<Conversation?> GetConversationByIdAsync(long conversationId, bool includeParticipants = true);
        Task<Conversation?> GetDirectConversationByKeyAsync(string directKey, bool includeParticipants = true);
        Task<List<Conversation>> GetUserConversationsAsync(string userId, int pageNumber, int pageSize, IReadOnlyCollection<string>? blockedUserIds = null, string? searchString = null);
        Task<long> CountUserConversationsAsync(string userId, IReadOnlyCollection<string>? blockedUserIds = null, string? searchString = null);
        Task<Dictionary<long, int>> GetUnreadCountsForUserAsync(string userId, IReadOnlyCollection<long> conversationIds);
        Task<int> GetTotalUnreadCountForUserAsync(string userId, IReadOnlyCollection<string>? blockedUserIds = null);
        Task AddConversationAsync(Conversation conversation);

        Task<ConversationParticipant?> GetParticipantAsync(long conversationId, string userId);

        Task<Message?> GetMessageByIdAsync(long messageId);
        Task<List<Message>> GetConversationMessagesAsync(long conversationId, long? beforeMessageId, int takeCount);
        Task AddMessageAsync(Message message);
    }
}
