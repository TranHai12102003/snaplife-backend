namespace SL.Domain.Security
{
    public sealed record BinaryPermissionRequirement
    {
        public string FunctionCode { get; }
        public long ActionValue { get; }
        public string? RoleName { get; }

        public BinaryPermissionRequirement(string functionCode, long actionValue, string? roleName = null)
        {
            if (string.IsNullOrWhiteSpace(functionCode))
            {
                throw new ArgumentException("FunctionCode cannot be null or whitespace.", nameof(functionCode));
            }

            if (actionValue <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(actionValue),
                    actionValue,
                    "ActionValue must be a positive binary permission mask.");
            }

            FunctionCode = functionCode.Trim().ToUpperInvariant();
            ActionValue = actionValue;
            RoleName = string.IsNullOrWhiteSpace(roleName) ? null : roleName.Trim();
        }
    }
}
