using SL.Domain.Entities.Common;
using SL.Domain.Enums;

namespace SL.Domain.Entities
{
    public class UserRelationship : BaseEntity
    {
        public string SourceUserId { get; set; } = null!;
        public string TargetUserId { get; set; } = null!;
        public RelationshipType Type { get; set; }
        public RelationshipStatus Status { get; set; } = RelationshipStatus.Accepted;
    }
}
