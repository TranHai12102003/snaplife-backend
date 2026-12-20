using SL.Domain.Entities.Common;
using SL.Domain.Enums;

namespace SL.Domain.Entities
{
    public class Conversation : BaseEntity
    {
        public ConversationType Type { get; set; } = ConversationType.Direct;

        /// <summary>
        /// Deterministic normalized pair key ("minUserId_maxUserId") for Direct 1-1 conversations.
        /// Unique filtered index prevents duplicate 1-1 rooms under concurrent replies.
        /// </summary>
        public string? DirectKey { get; set; }

        /// <summary>
        /// Reserved for Group Chat integration when Module 6 (Squad) is implemented.
        /// </summary>
        public long? GroupId { get; set; }

        public long? LastMessageId { get; set; }
        public string? LastMessagePreview { get; set; }
        public DateTime? LastMessageAt { get; set; }
        public string? LastSenderId { get; set; }

        public virtual ICollection<ConversationParticipant> Participants { get; set; } = new List<ConversationParticipant>();
        public virtual ICollection<Message> Messages { get; set; } = new List<Message>();
    }
}
