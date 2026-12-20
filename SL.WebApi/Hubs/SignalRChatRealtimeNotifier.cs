using Microsoft.AspNetCore.SignalR;
using SL.Domain.Interfaces.Services;
using SL.Domain.VModels.Chat;

namespace SL.WebApi.Hubs
{
    public sealed class SignalRChatRealtimeNotifier : IChatRealtimeNotifier
    {
        private readonly IHubContext<ChatHub> _hubContext;

        public SignalRChatRealtimeNotifier(IHubContext<ChatHub> hubContext)
        {
            _hubContext = hubContext;
        }

        public async Task NotifyMessageSentAsync(
            string senderId,
            IReadOnlyCollection<string> recipientUserIds,
            ChatMessageVModel messageForSender,
            ChatMessageVModel messageForRecipients,
            CancellationToken ct = default)
        {
            var tasks = new List<Task>(2);

            if (!string.IsNullOrWhiteSpace(senderId))
            {
                tasks.Add(_hubContext.Clients.User(senderId).SendAsync(
                    ChatHub.ClientEvents.ReceiveMessage,
                    new
                    {
                        ConversationId = messageForSender.ConversationId,
                        Message = messageForSender
                    },
                    ct));
            }

            if (recipientUserIds.Count > 0)
            {
                tasks.Add(_hubContext.Clients.Users(recipientUserIds.ToList()).SendAsync(
                    ChatHub.ClientEvents.ReceiveMessage,
                    new
                    {
                        ConversationId = messageForRecipients.ConversationId,
                        Message = messageForRecipients
                    },
                    ct));
            }

            if (tasks.Count > 0)
            {
                await Task.WhenAll(tasks);
            }
        }

        public Task NotifyMessagesReadAsync(
            long conversationId,
            string readerUserId,
            long lastReadMessageId,
            DateTime readAtUtc,
            IReadOnlyCollection<string> otherParticipantIds,
            CancellationToken ct = default)
        {
            if (otherParticipantIds.Count == 0)
            {
                return Task.CompletedTask;
            }

            return _hubContext.Clients.Users(otherParticipantIds.ToList()).SendAsync(
                ChatHub.ClientEvents.MessagesRead,
                new
                {
                    ConversationId = conversationId,
                    ReaderUserId = readerUserId,
                    LastReadMessageId = lastReadMessageId,
                    ReadAt = readAtUtc
                },
                ct);
        }

        public Task NotifyMessageRecalledAsync(
            long conversationId,
            long messageId,
            IReadOnlyCollection<string> participantUserIds,
            CancellationToken ct = default)
        {
            if (participantUserIds.Count == 0)
            {
                return Task.CompletedTask;
            }

            return _hubContext.Clients.Users(participantUserIds.ToList()).SendAsync(
                ChatHub.ClientEvents.MessageRecalled,
                new
                {
                    ConversationId = conversationId,
                    MessageId = messageId
                },
                ct);
        }
    }
}
