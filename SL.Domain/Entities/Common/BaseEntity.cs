namespace SL.Domain.Entities.Common
{
    public abstract class BaseEntity : AuditEntity
    {
        public long Id { get; set; }
    }
}
