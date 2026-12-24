namespace SL.Domain.Entities
{
    public class PostRecipient
    {
        public long PostId { get; set; }
        public string UserId { get; set; } = null!;
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

        public virtual Post Post { get; set; } = null!;
    }
}
