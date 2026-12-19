using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Engine;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices.Permission;
using SL.Domain.VModels.Permission;

namespace SL.Services.Services.Permission
{
    public sealed class ActionService : IActionService
    {
        private readonly IActionRepository _actionRepository;
        private readonly IPermissionMaskEngine _maskEngine;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPermissionCacheService _cacheService;

        public ActionService(
            IActionRepository actionRepository,
            IPermissionMaskEngine maskEngine,
            IUnitOfWork unitOfWork,
            IPermissionCacheService cacheService)
        {
            _actionRepository = actionRepository;
            _maskEngine = maskEngine;
            _unitOfWork = unitOfWork;
            _cacheService = cacheService;
        }

        public async Task<ResponseResult> GetAllAsync(bool activeOnly = false, CancellationToken ct = default)
        {
            var actions = await _actionRepository.GetAllAsync(activeOnly, ct);
            var data = actions.Select(MapToVModel).ToList();
            return new SuccessResponseResult(data);
        }

        public async Task<ResponseResult> GetByIdAsync(long actionId, CancellationToken ct = default)
        {
            var action = await _actionRepository.GetByIdAsync(actionId, ct);
            if (action == null)
            {
                return new ErrorResponseResult($"Action '{actionId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
            }

            return new SuccessResponseResult(MapToVModel(action));
        }

        public async Task<ResponseResult> CreateAsync(ActionCreateRequest request, CancellationToken ct = default)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Name))
            {
                return new ErrorResponseResult("Action Id and Name are required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            if (!_maskEngine.IsSingleBit(request.Id))
            {
                return new ErrorResponseResult(
                    $"Action Id '{request.Id}' must be a positive power of two (1, 2, 4, 8, 16, ...).",
                    PermissionConstants.ErrorCodes.ValidationError);
            }

            if (await _actionRepository.ExistsAsync(request.Id, ct))
            {
                return new ErrorResponseResult($"Action bit '{request.Id}' already exists.", PermissionConstants.ErrorCodes.Duplicate);
            }

            var entity = new AppAction
            {
                Id = request.Id,
                Name = request.Name.Trim(),
                SortOrder = request.SortOrder,
                IsActive = request.IsActive
            };

            await _actionRepository.AddAsync(entity, ct);
            await _unitOfWork.SaveChangesAsync();
            await _cacheService.InvalidateAllPermissionsAsync(ct);

            return new SuccessResponseResult(MapToVModel(entity), "Action created successfully.");
        }

        public async Task<ResponseResult> UpdateAsync(long actionId, ActionUpdateRequest request, CancellationToken ct = default)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Name))
            {
                return new ErrorResponseResult("Action Name is required.", PermissionConstants.ErrorCodes.ValidationError);
            }

            var entity = await _actionRepository.GetByIdAsync(actionId, ct);
            if (entity == null)
            {
                return new ErrorResponseResult($"Action '{actionId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
            }

            entity.Name = request.Name.Trim();
            entity.SortOrder = request.SortOrder;
            entity.IsActive = request.IsActive;

            await _unitOfWork.SaveChangesAsync();
            await _cacheService.InvalidateAllPermissionsAsync(ct);

            return new SuccessResponseResult(MapToVModel(entity), "Action updated successfully.");
        }

        public async Task<ResponseResult> DeleteAsync(long actionId, CancellationToken ct = default)
        {
            var entity = await _actionRepository.GetByIdAsync(actionId, ct);
            if (entity == null)
            {
                return new ErrorResponseResult($"Action '{actionId}' was not found.", PermissionConstants.ErrorCodes.NotFound);
            }

            if (await _actionRepository.IsInUseAsync(actionId, ct))
            {
                return new ErrorResponseResult(
                    $"Cannot delete Action '{actionId}' because it is assigned to one or more Functions.",
                    PermissionConstants.ErrorCodes.CannotDelete);
            }

            _actionRepository.Remove(entity);
            await _unitOfWork.SaveChangesAsync();
            await _cacheService.InvalidateAllPermissionsAsync(ct);

            return new SuccessResponseResult("Action deleted successfully.");
        }

        private static ActionVModel MapToVModel(AppAction action) => new()
        {
            Id = action.Id,
            Name = action.Name,
            SortOrder = action.SortOrder,
            IsActive = action.IsActive
        };
    }
}
