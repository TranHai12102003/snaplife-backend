using SL.Domain.Entities.Common;

namespace SL.Domain.Entities
{
    public class PostMedia : BaseEntity
    {
        public long PostId { get; set; }
        public long FileId { get; set; }
        public int DisplayOrder { get; set; } = 0;
        public string? MediaType { get; set; }

        public virtual Post Post { get; set; } = null!;
        public virtual SysFile File { get; set; } = null!;
    }
}
