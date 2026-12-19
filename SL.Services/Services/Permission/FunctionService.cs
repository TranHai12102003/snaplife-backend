using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices.Permission;
using SL.Domain.VModels.Permission;

namespace SL.Services.Services.Permission
{
    public sealed class FunctionService : IFunctionService
    {
        private readonly IFunctionRepository _functionRepository;
        private readonly IActionRepository _actionRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPermissionCacheService _cacheService;

        public FunctionService(
            IFunctionRepository functionRepository,
            IActionRepository actionRepository,
            IUnitOfWork unitOfWork,
            IPermissionCacheService cacheService)
        {
            _functionRepository = functionRepository;
            _actionRepository = actionRepository;
            _unitOfWork = unitOfWork;
            _cacheService = cacheService;
        }

        public async Task<ResponseResult> GetAllAsync(bool activeOnly = false, CancellationToken ct = default)
        {
            var functions = await _functionRepository.GetAllAsync(activeOnly, ct);
            var data = functions.Select(MapToVModel).ToList();
            return new SuccessResponseResult(data);
        }

        public async Task<ResponseResult> GetTreeAsync(bool activeOnly = false, CancellationToken ct = default)
        {
            var functions = await _functionRepository.GetAllAsync(activeOnly, ct);
            var nodes = functions.Select(f =>
            {
                var vm = MapToVModel(f);
                return new FunctionTreeNodeVModel
                {
                    Id = vm.Id,
                    Name = vm.Name,
                    Url = vm.Url,
                    ParentId = vm.ParentId,
                    SortOrder = vm.SortOrder,
                    CssClass = vm.CssClass,
                    IsActive = vm.IsActive,
                    SupportedMask = vm.SupportedMask,
                    SupportedActionIds = vm.SupportedActionIds
                };
            }).ToDictionary(n => n.Id, StringComparer.OrdinalIgnoreCase);

            var roots = new List<FunctionTreeNodeVModel>();
            foreach (var node in nodes.Values.OrderBy(n => n.SortOrder).ThenBy(n => n.Id))
            {
                if (!string.IsNullOrWhiteSpace(node.ParentId) && nodes.TryGetValue(node.ParentId, out var parent))
                {
                    parent.Children.Add(node);
                }
                else
                {
                    roots.Add(node);
                }
            }

            return new SuccessResponseResult(roots);
        }

        public async Task<ResponseResult> GetByIdAsync(string functionId, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(functionId))
            {
                return new ErrorResponseResult("FunctionId is required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var fn = await _functionRepository.GetByIdAsync(functionId, includeActions: true, ct);
            if (fn == null)
            {
                return new ErrorResponseResult($"Function '{functionId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
            }

            return new SuccessResponseResult(MapToVModel(fn));
        }

        public async Task<ResponseResult> CreateAsync(FunctionCreateRequest request, CancellationToken ct = default)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Id) || string.IsNullOrWhiteSpace(request.Name))
            {
                return new ErrorResponseResult("Function Id and Name are required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var normalizedId = request.Id.Trim().ToUpperInvariant();
            if (await _functionRepository.ExistsAsync(normalizedId, ct))
            {
                return new ErrorResponseResult($"Function '{normalizedId}' already exists.", PermissionConstants.ErrorCodes.Duplicate);
            }

            string? normalizedParentId = null;
            if (!string.IsNullOrWhiteSpace(request.ParentId))
            {
                normalizedParentId = request.ParentId.Trim().ToUpperInvariant();
                if (normalizedParentId == normalizedId)
                {
                    return new ErrorResponseResult("Function cannot be its own parent.", PermissionConstants.ErrorCodes.ValidationError);
                }

                if (!await _functionRepository.ExistsAsync(normalizedParentId, ct))
                {
                    return new ErrorResponseResult($"Parent Function '{normalizedParentId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
                }
            }

            var validActionIds = new List<long>();
            if (request.ActionIds != null && request.ActionIds.Count > 0)
            {
                var allActions = await _actionRepository.GetAllAsync(activeOnly: false, ct);
                var validSet = allActions.Select(a => a.Id).ToHashSet();
                foreach (var aid in request.ActionIds.Distinct())
                {
                    if (!validSet.Contains(aid))
                    {
                        return new ErrorResponseResult($"Action '{aid}' does not exist.", PermissionConstants.ErrorCodes.ValidationError);
                    }
                    validActionIds.Add(aid);
                }
            }

            var entity = new AppFunction
            {
                Id = normalizedId,
                Name = request.Name.Trim(),
                Url = request.Url?.Trim(),
                ParentId = normalizedParentId,
                SortOrder = request.SortOrder,
                CssClass = request.CssClass?.Trim(),
                IsActive = request.IsActive
            };

            await _functionRepository.AddAsync(entity, ct);
            await _unitOfWork.SaveChangesAsync();

            if (validActionIds.Count > 0)
            {
                await _functionRepository.ReplaceFunctionActionsAsync(normalizedId, validActionIds, ct);
                await _unitOfWork.SaveChangesAsync();
            }

            await _cacheService.InvalidateAllPermissionsAsync(ct);

            var created = await _functionRepository.GetByIdAsync(normalizedId, includeActions: true, ct);
            return new SuccessResponseResult(MapToVModel(created ?? entity), "Function created successfully.");
        }

        public async Task<ResponseResult> UpdateAsync(string functionId, FunctionUpdateRequest request, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(functionId) || request == null || string.IsNullOrWhiteSpace(request.Name))
            {
                return new ErrorResponseResult("FunctionId and Name are required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var entity = await _functionRepository.GetByIdAsync(functionId, includeActions: true, ct);
            if (entity == null)
            {
                return new ErrorResponseResult($"Function '{functionId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
            }

            string? normalizedParentId = null;
            if (!string.IsNullOrWhiteSpace(request.ParentId))
            {
                normalizedParentId = request.ParentId.Trim().ToUpperInvariant();
                if (normalizedParentId == entity.Id)
                {
                    return new ErrorResponseResult("Function cannot be its own parent.", PermissionConstants.ErrorCodes.ValidationError);
                }

                if (!await _functionRepository.ExistsAsync(normalizedParentId, ct))
                {
                    return new ErrorResponseResult($"Parent Function '{normalizedParentId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
                }
            }

            entity.Name = request.Name.Trim();
            entity.Url = request.Url?.Trim();
            entity.ParentId = normalizedParentId;
            entity.SortOrder = request.SortOrder;
            entity.CssClass = request.CssClass?.Trim();
            entity.IsActive = request.IsActive;

            await _unitOfWork.SaveChangesAsync();
            await _cacheService.InvalidateAllPermissionsAsync(ct);

            return new SuccessResponseResult(MapToVModel(entity), "Function updated successfully.");
        }

        public async Task<ResponseResult> DeleteAsync(string functionId, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(functionId))
            {
                return new ErrorResponseResult("FunctionId is required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var entity = await _functionRepository.GetByIdAsync(functionId, includeActions: false, ct);
            if (entity == null)
            {
                return new ErrorResponseResult($"Function '{functionId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
            }

            if (await _functionRepository.HasChildrenAsync(entity.Id, ct))
            {
                return new ErrorResponseResult(
                    $"Cannot delete Function '{entity.Id}' because it still has child functions.",
                    PermissionConstants.ErrorCodes.CannotDelete);
            }

            _functionRepository.Remove(entity);
            await _unitOfWork.SaveChangesAsync();
            await _cacheService.InvalidateAllPermissionsAsync(ct);

            return new SuccessResponseResult("Function deleted successfully.");
        }

        public async Task<ResponseResult> AssignActionsAsync(
            string functionId,
            AssignActionsToFunctionRequest request,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(functionId) || request == null)
            {
                return new ErrorResponseResult("FunctionId and ActionIds are required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var entity = await _functionRepository.GetByIdAsync(functionId, includeActions: false, ct);
            if (entity == null)
            {
                return new ErrorResponseResult($"Function '{functionId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
            }

            var distinctIds = request.ActionIds.Distinct().ToList();
            if (distinctIds.Count > 0)
            {
                var allActions = await _actionRepository.GetAllAsync(activeOnly: false, ct);
                var validSet = allActions.Select(a => a.Id).ToHashSet();
                var invalid = distinctIds.Where(id => !validSet.Contains(id)).ToList();
                if (invalid.Count > 0)
                {
                    return new ErrorResponseResult(
                        $"Unknown action id(s): [{string.Join(", ", invalid)}].",
                        PermissionConstants.ErrorCodes.ValidationError);
                }
            }

            await _functionRepository.ReplaceFunctionActionsAsync(entity.Id, distinctIds, ct);
            await _unitOfWork.SaveChangesAsync();
            await _cacheService.InvalidateAllPermissionsAsync(ct);

            var updated = await _functionRepository.GetByIdAsync(entity.Id, includeActions: true, ct);
            return new SuccessResponseResult(MapToVModel(updated ?? entity), "Function actions updated successfully.");
        }

        private static FunctionVModel MapToVModel(AppFunction fn)
        {
            var activeActionIds = fn.ActionInFunctions
                .Where(aif => aif.Action == null || aif.Action.IsActive)
                .Select(aif => aif.ActionId)
                .Distinct()
                .OrderBy(id => id)
                .ToList();

            long supportedMask = 0;
            foreach (var aid in activeActionIds)
            {
                supportedMask |= aid;
            }

            return new FunctionVModel
            {
                Id = fn.Id,
                Name = fn.Name,
                Url = fn.Url,
                ParentId = fn.ParentId,
                SortOrder = fn.SortOrder,
                CssClass = fn.CssClass,
                IsActive = fn.IsActive,
                SupportedMask = supportedMask,
                SupportedActionIds = activeActionIds
            };
        }
    }
}
