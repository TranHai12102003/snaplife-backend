using SL.Domain.Entities.Common;
using SL.Domain.Enums;

namespace SL.Domain.Entities
{
    public class Reaction : BaseEntity
    {
        public string UserId { get; set; } = null!;
        public ReactionTargetType TargetType { get; set; }
        public long TargetId { get; set; }
        public ReactionType Type { get; set; } = ReactionType.Like;
        public string? Emoji { get; set; }
    }
}
