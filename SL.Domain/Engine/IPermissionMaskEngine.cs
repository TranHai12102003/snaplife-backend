using SL.Domain.Enums;

namespace SL.Domain.Engine
{
    /// <summary>
    /// Stateless, pure bitwise engine for binary permission calculation, validation, merging, and authorization checks.
    /// </summary>
    public interface IPermissionMaskEngine
    {
        bool IsSingleBit(long value);
        long ComputeMask(IEnumerable<long> actionBits);
        long ComputeMask(params ActionType[] actions);
        IReadOnlyList<long> ExtractBits(long mask);
        PermissionMaskValidationResult ValidateMask(long requestedMask, long supportedMask);
        long CombineGrantOnly(IEnumerable<long> roleMasks, long userDirectMask = 0);
        long CombineForRoleScope(long? specificRoleMask, long userDirectMask, bool includeUserDirect = true);
        long ApplyFutureDeny(long effectiveAllowMask, long denyMask);
        bool HasPermission(long grantedMask, long requiredMask);
        bool HasPermission(long grantedMask, ActionType requiredAction);
        bool HasGroupPermission(long grantedMask, GroupActionType requiredAction);
        bool TryParseMask(string? claimValue, out long mask);
        long AddPermission(long currentMask, long actionBit);
        long RemovePermission(long currentMask, long actionBit);
    }
}
