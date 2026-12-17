using SL.Domain.Entities.Common;

namespace SL.Domain.Entities
{
    public class UserDevice : BaseEntity
    {
        public string UserId { get; set; } = null!;
        public string DeviceToken { get; set; } = null!;
        public string? DeviceType { get; set; }
        public string? DeviceName { get; set; }
        public DateTime LastActive { get; set; } = DateTime.UtcNow;
    }
}
