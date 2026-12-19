namespace SL.Domain.Common.Constants
{
    public static class PermissionConstants
    {
        /// <summary>
        /// Prefix used in AspNetRoleClaims and AspNetUserClaims for binary PermissionMask values.
        /// Example: ClaimType = "perm:POSTS", ClaimValue = "15".
        /// </summary>
        public const string ClaimPrefix = "perm:";

        public static class JwtClaimTypes
        {
            public const string UserId = "uid";
            public const string BinaryPermissions = "bp";
            public const string PermissionVersion = "pver";
        }

        /// <summary>
        /// Compile-time FunctionCode constants matching dbo.Functions.Id.
        /// </summary>
        public static class Functions
        {
            // System administration tree
            public const string System = "SYSTEM";
            public const string Users = "USERS";
            public const string Roles = "ROLES";
            public const string FunctionsManagement = "FUNCTIONS";
            public const string ActionsManagement = "ACTIONS";

            // SnapLife application tree
            public const string App = "APP";
            public const string Posts = "POSTS";
            public const string Expenses = "EXPENSES";
            public const string Friends = "FRIENDS";
            public const string Files = "FILES";
            public const string Squads = "SQUADS";
            public const string Chat = "CHAT";
        }

        /// <summary>
        /// Compile-time RoleName constants aligned with Strings.StaticRoles &amp; dbo.AspNetRoles.Name.
        /// </summary>
        public static class Roles
        {
            public const string Administrator = Strings.StaticRoles.Admin;
            public const string Moderator = Strings.StaticRoles.Mod;
            public const string Member = Strings.StaticRoles.Mem;
        }

        public static class ErrorCodes
        {
            public const string Unauthenticated = "UNAUTHENTICATED";
            public const string TokenRevoked = "TOKEN_REVOKED";
            public const string UserInactive = "USER_INACTIVE";
            public const string PermissionVersionMismatch = "PERMISSION_VERSION_MISMATCH";
            public const string InvalidPermissionClaims = "INVALID_PERMISSION_CLAIMS";
            public const string ForbiddenInsufficientPermission = "FORBIDDEN_INSUFFICIENT_PERMISSION";
            public const string NotFound = "NOT_FOUND";
            public const string ValidationError = "VALIDATION_ERROR";
            public const string Duplicate = "DUPLICATE";
            public const string CannotDelete = "CANNOT_DELETE";
        }

        public static string BuildClaimType(string functionId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(functionId);
            return $"{ClaimPrefix}{functionId.Trim().ToUpperInvariant()}";
        }

        public static bool TryExtractFunctionId(string? claimType, out string functionId)
        {
            if (!string.IsNullOrWhiteSpace(claimType) &&
                claimType.StartsWith(ClaimPrefix, StringComparison.OrdinalIgnoreCase) &&
                claimType.Length > ClaimPrefix.Length)
            {
                functionId = claimType[ClaimPrefix.Length..].Trim().ToUpperInvariant();
                return !string.IsNullOrEmpty(functionId);
            }

            functionId = string.Empty;
            return false;
        }
    }
}
