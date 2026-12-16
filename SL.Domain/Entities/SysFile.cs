using System.ComponentModel.DataAnnotations.Schema;
using SL.Domain.Entities.Common;

namespace SL.Domain.Entities
{
    [Table("MediaFiles")]
    public class SysFile : BaseEntity
    {
        public string FileName { get; set; } = null!;
        public string FilePath { get; set; } = null!;
        public string? FileType { get; set; }
        public string? MimeType { get; set; }
        public long? FileSize { get; set; }
        public string? StorageProvider { get; set; } = "Local";
        public int? Width { get; set; }
        public int? Height { get; set; }
        public int? Duration { get; set; }
    }
}
