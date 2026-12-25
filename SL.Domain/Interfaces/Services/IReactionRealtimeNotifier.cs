using SL.Domain.Enums;

namespace SL.Domain.Interfaces.Services
{
    public sealed class PostReactionUpdatedEvent
    {
        public long PostId { get; set; }
        public string PostAuthorId { get; set; } = null!;
        public string ActorId { get; set; } = null!;
        public bool IsReacted { get; set; }
        public ReactionType? CurrentReaction { get; set; }
        public string? CurrentReactionEmoji { get; set; }
        public int TotalReactions { get; set; }
        public List<ReactionType> TopReactions { get; set; } = new();
        public List<string> TopReactionEmojis { get; set; } = new();
        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// Abstraction for broadcasting real-time post reaction updates (SignalR in SL.WebApi).
    /// </summary>
    public interface IReactionRealtimeNotifier
    {
        Task NotifyPostReactionUpdatedAsync(
            IReadOnlyCollection<string> targetUserIds,
            PostReactionUpdatedEvent payload,
            CancellationToken ct = default);
    }
}
