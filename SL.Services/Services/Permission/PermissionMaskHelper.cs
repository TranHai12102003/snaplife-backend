using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Engine;
using SL.Domain.Entities;
using SL.Domain.VModels.Permission;

namespace SL.Services.Services.Permission
{
    internal static class PermissionMaskHelper
    {
        public static long ComputeSupportedMask(AppFunction fn)
        {
            long supportedMask = 0;
            foreach (var aif in fn.ActionInFunctions)
            {
                if (aif.Action == null || aif.Action.IsActive)
                {
                    supportedMask |= aif.ActionId;
                }
            }

            return supportedMask;
        }

        public static (Dictionary<string, long>? Targets, ErrorResponseResult? Error) ValidatePermissionAssignments(
            IEnumerable<PermissionEntryRequest> permissions,
            IReadOnlyDictionary<string, long> supportedMaskMap,
            IPermissionMaskEngine maskEngine)
        {
            var validatedTargets = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in permissions)
            {
                var functionId = item.FunctionId?.Trim().ToUpperInvariant() ?? string.Empty;
                if (string.IsNullOrEmpty(functionId))
                {
                    return (null, new ErrorResponseResult(
                        "FunctionId cannot be empty.",
                        PermissionConstants.ErrorCodes.ValidationError));
                }

                if (validatedTargets.ContainsKey(functionId))
                {
                    return (null, new ErrorResponseResult(
                        $"Duplicate FunctionId '{functionId}' in request.",
                        PermissionConstants.ErrorCodes.ValidationError));
                }

                if (!supportedMaskMap.TryGetValue(functionId, out var supportedMask))
                {
                    return (null, new ErrorResponseResult(
                        $"Function '{functionId}' does not exist or is inactive.",
                        PermissionConstants.ErrorCodes.ValidationError));
                }

                var validation = maskEngine.ValidateMask(item.PermissionMask, supportedMask);
                if (!validation.IsValid)
                {
                    return (null, new ErrorResponseResult(
                        validation.ErrorMessage ?? $"Invalid PermissionMask for '{functionId}'.",
                        PermissionConstants.ErrorCodes.ValidationError));
                }

                validatedTargets[functionId] = item.PermissionMask;
            }

            return (validatedTargets, null);
        }
    }
}
