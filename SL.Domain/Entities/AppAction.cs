namespace SL.Domain.Entities
{
    /// <summary>
    /// Maps to dbo.Actions.
    /// Id is a power-of-two bigint BitValue (1, 2, 4, 8, 16, 32, 64, 128, 256) matching [Flags] ActionType : long.
    /// </summary>
    public class AppAction
    {
        public long Id { get; set; }
        public string Name { get; set; } = null!;
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;

        public virtual ICollection<ActionInFunction> ActionInFunctions { get; set; } = new List<ActionInFunction>();
    }
}
