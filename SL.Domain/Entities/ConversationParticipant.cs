using SL.Domain.Entities.Common;

namespace SL.Domain.Entities
{
    public class ConversationParticipant : BaseEntity
    {
        public long ConversationId { get; set; }
        public string UserId { get; set; } = null!;
        public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
        public long? LastReadMessageId { get; set; }
        public DateTime? LastReadAt { get; set; }
        public bool IsMuted { get; set; } = false;

        public virtual Conversation Conversation { get; set; } = null!;
    }
}
