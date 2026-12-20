using SL.Domain.Interfaces.Services;
using SL.Domain.VModels.Chat;

namespace SL.Infrastructures.Security
{
    /// <summary>
    /// Default no-op realtime notifier used in Phase C-1 before SignalR ChatHub is connected in Phase C-3.
    /// </summary>
    public sealed class NoOpChatRealtimeNotifier : IChatRealtimeNotifier
    {
        public Task NotifyMessageSentAsync(
            string senderId,
            IReadOnlyCollection<string> recipientUserIds,
            ChatMessageVModel messageForSender,
            ChatMessageVModel messageForRecipients,
            CancellationToken ct = default) => Task.CompletedTask;

        public Task NotifyMessagesReadAsync(
            long conversationId,
            string readerUserId,
            long lastReadMessageId,
            DateTime readAtUtc,
            IReadOnlyCollection<string> otherParticipantIds,
            CancellationToken ct = default) => Task.CompletedTask;

        public Task NotifyMessageRecalledAsync(
            long conversationId,
            long messageId,
            IReadOnlyCollection<string> participantUserIds,
            CancellationToken ct = default) => Task.CompletedTask;
    }
}
