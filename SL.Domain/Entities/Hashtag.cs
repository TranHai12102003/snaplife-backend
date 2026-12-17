using SL.Domain.Entities.Common;

namespace SL.Domain.Entities
{
    public class Hashtag : BaseEntity
    {
        public string Tag { get; set; } = null!;
        public int UsageCount { get; set; } = 0;

        public virtual ICollection<PostHashtag> PostHashtags { get; set; } = new List<PostHashtag>();
    }
}
