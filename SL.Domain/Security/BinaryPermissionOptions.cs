namespace SL.Domain.Security
{
    public sealed class BinaryPermissionOptions
    {
        public const string SectionName = "BinaryPermissionOptions";

        public bool IncludeUserDirectWhenRoleSpecified { get; set; } = true;
        public bool EnableSecurityStateValidation { get; set; } = true;
    }
}
