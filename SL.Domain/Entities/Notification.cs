using SL.Domain.Entities.Common;
using SL.Domain.Enums;

namespace SL.Domain.Entities
{
    public class Notification : BaseEntity
    {
        public string ReceiverId { get; set; } = null!;
        public string? ActorId { get; set; }
        public NotificationType Type { get; set; }
        public long? EntityId { get; set; }
        public string Message { get; set; } = null!;
        public bool IsRead { get; set; } = false;
        public DateTime? ReadAt { get; set; }
    }
}
