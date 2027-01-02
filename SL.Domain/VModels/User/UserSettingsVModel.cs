namespace SL.Domain.VModels.User
{
    public class UserSettingsVModel
    {
        public bool IsPrivate { get; set; }
        public decimal? MonthlyExpenseBudget { get; set; }
    }

    public class UpdateUserSettingsRequest
    {
        public bool? IsPrivate { get; set; }
        public decimal? MonthlyExpenseBudget { get; set; }
        public bool ClearMonthlyExpenseBudget { get; set; } = false;
    }
}
