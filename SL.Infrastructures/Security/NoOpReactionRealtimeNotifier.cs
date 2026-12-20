using SL.Domain.Interfaces.Services;

namespace SL.Infrastructures.Security
{
    public sealed class NoOpReactionRealtimeNotifier : IReactionRealtimeNotifier
    {
        public Task NotifyPostReactionUpdatedAsync(
            IReadOnlyCollection<string> targetUserIds,
            PostReactionUpdatedEvent payload,
            CancellationToken ct = default) => Task.CompletedTask;
    }
}
