using SL.Domain.Entities.Common;

namespace SL.Domain.Entities
{
    public class Bookmark : BaseEntity
    {
        public string UserId { get; set; } = null!;
        public long PostId { get; set; }
        public string CollectionName { get; set; } = "All";

        public virtual Post Post { get; set; } = null!;
    }
}
