using SL.Domain.Entities.Common;
using SL.Domain.Enums;

namespace SL.Domain.Entities
{
    public class Message : BaseEntity
    {
        public long ConversationId { get; set; }
        public string SenderId { get; set; } = null!;
        public string? Content { get; set; }
        public MessageType MessageType { get; set; } = MessageType.Text;

        /// <summary>
        /// Optional reference to the Snap post this message is replying to (Locket-style Snap Reply).
        /// </summary>
        public long? RepliedPostId { get; set; }

        /// <summary>
        /// Optional attached image file from MediaFiles.
        /// </summary>
        public long? FileId { get; set; }

        /// <summary>
        /// True when the sender recalled/unsent the message.
        /// </summary>
        public bool IsRecalled { get; set; } = false;

        public virtual Conversation Conversation { get; set; } = null!;
        public virtual Post? RepliedPost { get; set; }
        public virtual SysFile? File { get; set; }
    }
}
