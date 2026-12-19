namespace SL.Domain.Entities
{
    /// <summary>
    /// Maps to dbo.ActionInFunctions. Composite PK: (FunctionId, ActionId).
    /// Defines which binary action bits are valid for each Function.
    /// </summary>
    public class ActionInFunction
    {
        public string FunctionId { get; set; } = null!;
        public long ActionId { get; set; }

        public virtual AppFunction Function { get; set; } = null!;
        public virtual AppAction Action { get; set; } = null!;
    }
}
