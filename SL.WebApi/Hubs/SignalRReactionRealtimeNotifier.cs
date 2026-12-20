using Microsoft.AspNetCore.SignalR;
using SL.Domain.Interfaces.Services;

namespace SL.WebApi.Hubs
{
    public sealed class SignalRReactionRealtimeNotifier : IReactionRealtimeNotifier
    {
        private readonly IHubContext<ChatHub> _hubContext;
        private readonly IChatPresenceTracker _presenceTracker;

        public SignalRReactionRealtimeNotifier(
            IHubContext<ChatHub> hubContext,
            IChatPresenceTracker presenceTracker)
        {
            _hubContext = hubContext;
            _presenceTracker = presenceTracker;
        }

        public Task NotifyPostReactionUpdatedAsync(
            IReadOnlyCollection<string> targetUserIds,
            PostReactionUpdatedEvent payload,
            CancellationToken ct = default)
        {
            if (targetUserIds.Count == 0)
            {
                return Task.CompletedTask;
            }

            var onlineRecipients = targetUserIds
                .Where(uid => !string.IsNullOrWhiteSpace(uid) && _presenceTracker.IsUserOnline(uid))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (onlineRecipients.Count == 0)
            {
                return Task.CompletedTask;
            }

            return _hubContext.Clients.Users(onlineRecipients).SendAsync(
                ChatHub.ClientEvents.PostReactionUpdated,
                payload,
                ct);
        }
    }
}
