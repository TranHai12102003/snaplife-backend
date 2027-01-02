using SL.Domain.Entities.Common;

namespace SL.Domain.Entities
{
    public class UserSettings : BaseEntity
    {
        public string UserId { get; set; } = null!;
        public decimal? MonthlyExpenseBudget { get; set; }
    }
}
