using SL.Domain.VModels.Chat;

namespace SL.Domain.Interfaces.Services
{
    /// <summary>
    /// Abstraction for pushing real-time chat events (SignalR in Phase C-3, NoOp in Phase C-1).
    /// </summary>
    public interface IChatRealtimeNotifier
    {
        Task NotifyMessageSentAsync(
            string senderId,
            IReadOnlyCollection<string> recipientUserIds,
            ChatMessageVModel messageForSender,
            ChatMessageVModel messageForRecipients,
            CancellationToken ct = default);

        Task NotifyMessagesReadAsync(
            long conversationId,
            string readerUserId,
            long lastReadMessageId,
            DateTime readAtUtc,
            IReadOnlyCollection<string> otherParticipantIds,
            CancellationToken ct = default);

        Task NotifyMessageRecalledAsync(
            long conversationId,
            long messageId,
            IReadOnlyCollection<string> participantUserIds,
            CancellationToken ct = default);
    }
}
