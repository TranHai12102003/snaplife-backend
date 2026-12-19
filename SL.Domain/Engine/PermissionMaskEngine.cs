using System.Globalization;
using SL.Domain.Enums;

namespace SL.Domain.Engine
{
    public sealed class PermissionMaskEngine : IPermissionMaskEngine
    {
        public bool IsSingleBit(long value) =>
            value > 0 && (value & (value - 1)) == 0;

        public long ComputeMask(IEnumerable<long> actionBits)
        {
            ArgumentNullException.ThrowIfNull(actionBits);

            long mask = 0;
            foreach (var bit in actionBits)
            {
                if (!IsSingleBit(bit))
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(actionBits),
                        bit,
                        $"Action bit value '{bit}' must be a positive power of two (e.g. 1, 2, 4, 8, ...).");
                }

                mask |= bit;
            }

            return mask;
        }

        public long ComputeMask(params ActionType[] actions)
        {
            ArgumentNullException.ThrowIfNull(actions);

            long mask = 0;
            foreach (var action in actions)
            {
                var value = (long)action;
                if (value < 0)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(actions),
                        value,
                        "ActionType mask value cannot be negative.");
                }

                mask |= value;
            }

            return mask;
        }

        public IReadOnlyList<long> ExtractBits(long mask)
        {
            if (mask < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(mask), mask, "PermissionMask cannot be negative.");
            }

            if (mask == 0)
            {
                return Array.Empty<long>();
            }

            var bits = new List<long>();
            var remaining = mask;
            while (remaining != 0)
            {
                var lowestBit = remaining & -remaining;
                bits.Add(lowestBit);
                remaining ^= lowestBit;
            }

            return bits;
        }

        public PermissionMaskValidationResult ValidateMask(long requestedMask, long supportedMask)
        {
            if (supportedMask < 0)
            {
                return PermissionMaskValidationResult.Invalid(
                    requestedMask,
                    supportedMask,
                    requestedMask,
                    Array.Empty<long>(),
                    "SupportedMask of the Function cannot be negative.");
            }

            if (requestedMask < 0)
            {
                return PermissionMaskValidationResult.Invalid(
                    requestedMask,
                    supportedMask,
                    requestedMask,
                    Array.Empty<long>(),
                    "PermissionMask cannot be negative.");
            }

            var unsupportedMask = requestedMask & ~supportedMask;
            if (unsupportedMask == 0)
            {
                return PermissionMaskValidationResult.Valid(requestedMask, supportedMask);
            }

            var unsupportedBits = ExtractBits(unsupportedMask);
            var formattedBits = string.Join(", ", unsupportedBits);
            return PermissionMaskValidationResult.Invalid(
                requestedMask,
                supportedMask,
                unsupportedMask,
                unsupportedBits,
                $"PermissionMask {requestedMask} contains unsupported action bit(s): [{formattedBits}]. SupportedMask is {supportedMask}.");
        }

        public long CombineGrantOnly(IEnumerable<long> roleMasks, long userDirectMask = 0)
        {
            ArgumentNullException.ThrowIfNull(roleMasks);

            if (userDirectMask < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(userDirectMask),
                    userDirectMask,
                    "User direct PermissionMask cannot be negative.");
            }

            long effectiveMask = userDirectMask;
            foreach (var roleMask in roleMasks)
            {
                if (roleMask < 0)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(roleMasks),
                        roleMask,
                        "Role PermissionMask cannot be negative.");
                }

                effectiveMask |= roleMask;
            }

            return effectiveMask;
        }

        public long CombineForRoleScope(long? specificRoleMask, long userDirectMask, bool includeUserDirect = true)
        {
            if (userDirectMask < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(userDirectMask),
                    userDirectMask,
                    "User direct PermissionMask cannot be negative.");
            }

            if (specificRoleMask is null)
            {
                return 0;
            }

            if (specificRoleMask.Value < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(specificRoleMask),
                    specificRoleMask.Value,
                    "Role PermissionMask cannot be negative.");
            }

            return includeUserDirect
                ? specificRoleMask.Value | userDirectMask
                : specificRoleMask.Value;
        }

        public long ApplyFutureDeny(long effectiveAllowMask, long denyMask)
        {
            if (effectiveAllowMask < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(effectiveAllowMask), effectiveAllowMask, "Allow mask cannot be negative.");
            }

            if (denyMask < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(denyMask), denyMask, "Deny mask cannot be negative.");
            }

            return effectiveAllowMask & ~denyMask;
        }

        public bool HasPermission(long grantedMask, long requiredMask)
        {
            // Fail-closed: never allow zero or negative requiredMask to bypass authorization.
            if (grantedMask <= 0 || requiredMask <= 0)
            {
                return false;
            }

            return (grantedMask & requiredMask) == requiredMask;
        }

        public bool HasPermission(long grantedMask, ActionType requiredAction) =>
            HasPermission(grantedMask, (long)requiredAction);

        public bool HasGroupPermission(long grantedMask, GroupActionType requiredAction) =>
            HasPermission(grantedMask, (long)requiredAction);

        public bool TryParseMask(string? claimValue, out long mask)
        {
            if (string.IsNullOrEmpty(claimValue))
            {
                mask = 0;
                return false;
            }

            if (long.TryParse(claimValue, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed >= 0)
            {
                mask = parsed;
                return true;
            }

            mask = 0;
            return false;
        }

        public long AddPermission(long currentMask, long actionBit)
        {
            if (currentMask < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(currentMask), currentMask, "Current PermissionMask cannot be negative.");
            }

            if (!IsSingleBit(actionBit))
            {
                throw new ArgumentOutOfRangeException(nameof(actionBit), actionBit, "Action bit must be a positive power of two.");
            }

            return currentMask | actionBit;
        }

        public long RemovePermission(long currentMask, long actionBit)
        {
            if (currentMask < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(currentMask), currentMask, "Current PermissionMask cannot be negative.");
            }

            if (!IsSingleBit(actionBit))
            {
                throw new ArgumentOutOfRangeException(nameof(actionBit), actionBit, "Action bit must be a positive power of two.");
            }

            return currentMask & ~actionBit;
        }
    }
}
