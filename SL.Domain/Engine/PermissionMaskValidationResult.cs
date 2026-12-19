namespace SL.Domain.Engine
{
    /// <summary>
    /// Result of validating a requested PermissionMask against a Function's SupportedMask (from ActionInFunctions).
    /// </summary>
    public sealed class PermissionMaskValidationResult
    {
        public bool IsValid { get; init; }
        public long RequestedMask { get; init; }
        public long SupportedMask { get; init; }
        public long UnsupportedMask { get; init; }
        public IReadOnlyList<long> UnsupportedBits { get; init; } = Array.Empty<long>();
        public string? ErrorMessage { get; init; }

        public static PermissionMaskValidationResult Valid(long requestedMask, long supportedMask) =>
            new()
            {
                IsValid = true,
                RequestedMask = requestedMask,
                SupportedMask = supportedMask,
                UnsupportedMask = 0,
                UnsupportedBits = Array.Empty<long>()
            };

        public static PermissionMaskValidationResult Invalid(
            long requestedMask,
            long supportedMask,
            long unsupportedMask,
            IReadOnlyList<long> unsupportedBits,
            string errorMessage) =>
            new()
            {
                IsValid = false,
                RequestedMask = requestedMask,
                SupportedMask = supportedMask,
                UnsupportedMask = unsupportedMask,
                UnsupportedBits = unsupportedBits,
                ErrorMessage = errorMessage
            };
    }
}
