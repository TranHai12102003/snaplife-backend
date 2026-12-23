namespace SL.Domain.VModels.Expense
{
    public class FoodCalendarSnapItemVModel
    {
        public long PostId { get; set; }
        public string? ThumbnailUrl { get; set; }
        public string? FoodName { get; set; }
        public string? CategoryName { get; set; }
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "VND";
        public string? LocationName { get; set; }
        public DateTime CreatedDate { get; set; }
    }

    public class FoodCalendarDayVModel
    {
        public DateOnly Date { get; set; }
        public decimal TotalAmount { get; set; }
        public string Currency { get; set; } = "VND";
        public int Count { get; set; }
        public string? ThumbnailUrl { get; set; }
        public List<string> FoodNames { get; set; } = new List<string>();
        public List<FoodCalendarSnapItemVModel> Items { get; set; } = new List<FoodCalendarSnapItemVModel>();
    }
}
