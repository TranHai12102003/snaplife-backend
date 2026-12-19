namespace SL.Domain.Entities
{
    /// <summary>
    /// Maps to dbo.Functions. Id is the unique FunctionCode (e.g. "POSTS", "EXPENSES", "USERS").
    /// </summary>
    public class AppFunction
    {
        public string Id { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string? Url { get; set; }
        public string? ParentId { get; set; }
        public int SortOrder { get; set; }
        public string? CssClass { get; set; }
        public bool IsActive { get; set; } = true;

        public virtual AppFunction? Parent { get; set; }
        public virtual ICollection<AppFunction> Children { get; set; } = new List<AppFunction>();
        public virtual ICollection<ActionInFunction> ActionInFunctions { get; set; } = new List<ActionInFunction>();
    }
}
