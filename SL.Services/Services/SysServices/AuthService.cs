using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices.ISysServices;
using SL.Domain.IServices.Permission;
using SL.Domain.Security;
using SL.Domain.VModels.SysVModels;
using SL.Services.Mappings;

namespace SL.Services.Services.SysServices
{
    public class AuthService : IAuthService
    {
        private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(30);

        private readonly IIdentityService _identityService;
        private readonly ITokenService _tokenService;
        private readonly IFileRepository _fileRepository;
        private readonly IRefreshTokenRepository _refreshTokenRepository;
        private readonly IUserPermissionService _userPermissionService;
        private readonly IPermissionCacheService _cacheService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public AuthService(
            IIdentityService identityService,
            ITokenService tokenService,
            IFileRepository fileRepository,
            IRefreshTokenRepository refreshTokenRepository,
            IUserPermissionService userPermissionService,
            IPermissionCacheService cacheService,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _identityService = identityService;
            _tokenService = tokenService;
            _fileRepository = fileRepository;
            _refreshTokenRepository = refreshTokenRepository;
            _userPermissionService = userPermissionService;
            _cacheService = cacheService;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<LoginResponse> Login(LoginVModel model)
        {
            var user = await _identityService.FindByEmailAsync(model.Email);
            if (user == null)
            {
                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = Strings.Messages.NotFoundEmail,
                    ErrorCode = PermissionConstants.ErrorCodes.NotFound
                };
            }

            if (user.IsActive != true)
            {
                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = Strings.Messages.InActiveAccount,
                    ErrorCode = PermissionConstants.ErrorCodes.UserInactive
                };
            }

            var isPasswordValid = await _identityService.CheckPasswordAsync(user.Id, model.Password);
            if (!isPasswordValid)
            {
                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = Strings.Messages.InValidPasswword,
                    ErrorCode = PermissionConstants.ErrorCodes.Unauthenticated
                };
            }

            return await IssueTokenPairForUserAsync(user, "Login successfully.");
        }

        public async Task<RegisterResponse> Register(RegisterVModel model)
        {
            var existingUser = await _identityService.FindByEmailAsync(model.Email);
            if (existingUser != null)
            {
                return new RegisterResponse
                {
                    IsSuccess = false,
                    Message = Strings.Messages.EmailAlreadyExists
                };
            }

            var userName = string.IsNullOrWhiteSpace(model.UserName)
                ? model.Email.Split('@')[0]
                : model.UserName.Trim();

            var userByUsername = await _identityService.FindByUserNameAsync(userName);
            if (userByUsername != null)
            {
                userName = $"{userName}_{Guid.NewGuid().ToString("N")[..6]}";
            }

            var newUser = new AppUser
            {
                UserName = userName,
                Email = model.Email,
                FirstName = model.FirstName,
                LastName = model.LastName,
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };

            var (createResult, createdUser) = await _identityService.CreateUserAsync(newUser, model.Password);
            if (!createResult.Succeeded || createdUser == null)
            {
                var errors = string.Join(", ", createResult.Errors);
                return new RegisterResponse
                {
                    IsSuccess = false,
                    Message = string.Format(Strings.Messages.GeneralError, errors)
                };
            }

            await _identityService.EnsureRoleAndAssignAsync(createdUser.Id, Strings.StaticRoles.Mem, "Regular Member");
            var roles = await _identityService.GetRolesAsync(createdUser.Id);
            var snapshot = await _userPermissionService.BuildUserPermissionSnapshotAsync(createdUser.Id);

            return new RegisterResponse
            {
                IsSuccess = true,
                Message = Strings.Messages.RegistrationSuccessful,
                User = AuthMappings.EntityToVModel(
                    createdUser,
                    roles,
                    snapshot?.PermissionVersion,
                    snapshot?.EffectivePermissionMasks)
            };
        }

        public async Task<LoginResponse> RefreshTokenAsync(RefreshTokenRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.RefreshToken))
            {
                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = "Refresh token is required.",
                    ErrorCode = PermissionConstants.ErrorCodes.ValidationError
                };
            }

            var storedToken = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken.Trim());
            if (storedToken == null || storedToken.IsRevoked || storedToken.IsUsed)
            {
                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = Strings.Messages.InvalidToken,
                    ErrorCode = PermissionConstants.ErrorCodes.TokenRevoked
                };
            }

            if (storedToken.ExpiryDate <= DateTime.UtcNow)
            {
                storedToken.IsRevoked = true;
                storedToken.UpdatedDate = DateTime.UtcNow;
                await _unitOfWork.SaveChangesAsync();

                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = Strings.Messages.ExpiredToken,
                    ErrorCode = PermissionConstants.ErrorCodes.TokenRevoked
                };
            }

            var user = await _identityService.FindByIdAsync(storedToken.UserId);
            if (user == null || user.IsActive != true)
            {
                storedToken.IsRevoked = true;
                storedToken.UpdatedDate = DateTime.UtcNow;
                await _unitOfWork.SaveChangesAsync();

                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = Strings.Messages.InActiveAccount,
                    ErrorCode = PermissionConstants.ErrorCodes.UserInactive
                };
            }

            // Token rotation: mark old refresh token as used and invalidate cached snapshot
            storedToken.IsUsed = true;
            storedToken.UpdatedDate = DateTime.UtcNow;
            storedToken.UpdatedBy = user.Id;

            if (!string.IsNullOrWhiteSpace(storedToken.JwtId))
            {
                await _cacheService.RevokeTokenAsync(storedToken.JwtId);
            }

            await _cacheService.InvalidateUserAsync(user.Id);
            return await IssueTokenPairForUserAsync(user, "Token refreshed successfully.");
        }

        public async Task<ResponseResult> LogoutAsync(LogoutRequest? request = null)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated, PermissionConstants.ErrorCodes.Unauthenticated);
            }

            // Immediately revoke the active JWT by its jti for its remaining lifetime
            var currentJti = _currentUser.Jti;
            if (!string.IsNullOrWhiteSpace(currentJti))
            {
                var remaining = _currentUser.TokenExpiresAtUtc.HasValue
                    ? _currentUser.TokenExpiresAtUtc.Value - DateTime.UtcNow
                    : (TimeSpan?)null;
                await _cacheService.RevokeTokenAsync(currentJti, remaining);
            }

            if (request?.AllDevices == true)
            {
                await _refreshTokenRepository.RevokeAllActiveByUserAsync(currentUserId);
                await _identityService.UpdateSecurityStampAsync(currentUserId);
                await _unitOfWork.SaveChangesAsync();
            }
            else if (!string.IsNullOrWhiteSpace(request?.RefreshToken))
            {
                var stored = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken.Trim());
                if (stored != null && string.Equals(stored.UserId, currentUserId, StringComparison.Ordinal))
                {
                    stored.IsRevoked = true;
                    stored.UpdatedDate = DateTime.UtcNow;
                    stored.UpdatedBy = currentUserId;
                    await _unitOfWork.SaveChangesAsync();
                }
            }

            await _cacheService.InvalidateUserAsync(currentUserId);
            return new SuccessResponseResult("Logged out successfully.");
        }

        public async Task<LoginResponse> ChangePasswordAsync(ChangePasswordRequest request)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = Strings.Messages.UserNotAuthenticated,
                    ErrorCode = PermissionConstants.ErrorCodes.Unauthenticated
                };
            }

            if (request == null ||
                string.IsNullOrWhiteSpace(request.CurrentPassword) ||
                string.IsNullOrWhiteSpace(request.NewPassword))
            {
                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = "Vui lòng nhập đầy đủ mật khẩu hiện tại và mật khẩu mới.",
                    ErrorCode = PermissionConstants.ErrorCodes.ValidationError
                };
            }

            if (!string.Equals(request.NewPassword, request.ConfirmNewPassword, StringComparison.Ordinal))
            {
                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = "Mật khẩu xác nhận không khớp.",
                    ErrorCode = PermissionConstants.ErrorCodes.ValidationError
                };
            }

            if (request.NewPassword.Length < 6)
            {
                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = "Mật khẩu mới phải có ít nhất 6 ký tự.",
                    ErrorCode = PermissionConstants.ErrorCodes.ValidationError
                };
            }

            if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
            {
                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = "Mật khẩu mới phải khác mật khẩu hiện tại.",
                    ErrorCode = PermissionConstants.ErrorCodes.ValidationError
                };
            }

            var user = await _identityService.FindByIdAsync(currentUserId);
            if (user == null)
            {
                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = Strings.Messages.NotFound,
                    ErrorCode = PermissionConstants.ErrorCodes.NotFound
                };
            }

            if (user.IsActive != true)
            {
                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = Strings.Messages.InActiveAccount,
                    ErrorCode = PermissionConstants.ErrorCodes.UserInactive
                };
            }

            var changeResult = await _identityService.ChangePasswordAsync(
                currentUserId,
                request.CurrentPassword,
                request.NewPassword);
            if (!changeResult.Succeeded)
            {
                var errorMsg = changeResult.Errors.Count > 0
                    ? string.Join(", ", changeResult.Errors)
                    : "Mật khẩu hiện tại không chính xác.";
                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = errorMsg,
                    ErrorCode = PermissionConstants.ErrorCodes.ValidationError
                };
            }

            // Revoke current JWT jti, all active refresh tokens on other devices, and rotate SecurityStamp
            var currentJti = _currentUser.Jti;
            if (!string.IsNullOrWhiteSpace(currentJti))
            {
                var remaining = _currentUser.TokenExpiresAtUtc.HasValue
                    ? _currentUser.TokenExpiresAtUtc.Value - DateTime.UtcNow
                    : (TimeSpan?)null;
                await _cacheService.RevokeTokenAsync(currentJti, remaining);
            }

            await _refreshTokenRepository.RevokeAllActiveByUserAsync(currentUserId);
            await _identityService.UpdateSecurityStampAsync(currentUserId);
            await _cacheService.InvalidateUserAsync(currentUserId);

            // Issue a fresh token pair for the current device so the active user stays signed in seamlessly
            return await IssueTokenPairForUserAsync(user, "Đổi mật khẩu thành công.");
        }

        public async Task<ResponseResult> DeactivateAccountAsync(DeactivateAccountRequest request)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(
                    Strings.Messages.UserNotAuthenticated,
                    PermissionConstants.ErrorCodes.Unauthenticated);
            }

            if (request == null || string.IsNullOrWhiteSpace(request.Password))
            {
                return new ErrorResponseResult(
                    "Vui lòng nhập mật khẩu để xác nhận vô hiệu hóa tài khoản.",
                    PermissionConstants.ErrorCodes.ValidationError);
            }

            var user = await _identityService.FindByIdAsync(currentUserId);
            if (user == null)
            {
                return new ErrorResponseResult(
                    Strings.Messages.NotFound,
                    PermissionConstants.ErrorCodes.NotFound);
            }

            if (user.IsActive != true)
            {
                return new ErrorResponseResult(
                    Strings.Messages.InActiveAccount,
                    PermissionConstants.ErrorCodes.UserInactive);
            }

            var isPasswordValid = await _identityService.CheckPasswordAsync(currentUserId, request.Password);
            if (!isPasswordValid)
            {
                return new ErrorResponseResult(
                    "Mật khẩu xác nhận không chính xác.",
                    PermissionConstants.ErrorCodes.Unauthenticated);
            }

            var deactivateResult = await _identityService.SetUserActiveAsync(
                currentUserId,
                isActive: false,
                updatedBy: currentUserId);
            if (!deactivateResult.Succeeded)
            {
                var err = deactivateResult.Errors.Count > 0
                    ? string.Join(", ", deactivateResult.Errors)
                    : "Không thể vô hiệu hóa tài khoản.";
                return new ErrorResponseResult(err);
            }

            var currentJti = _currentUser.Jti;
            if (!string.IsNullOrWhiteSpace(currentJti))
            {
                var remaining = _currentUser.TokenExpiresAtUtc.HasValue
                    ? _currentUser.TokenExpiresAtUtc.Value - DateTime.UtcNow
                    : (TimeSpan?)null;
                await _cacheService.RevokeTokenAsync(currentJti, remaining);
            }

            await _refreshTokenRepository.RevokeAllActiveByUserAsync(currentUserId);
            await _unitOfWork.SaveChangesAsync();
            await _cacheService.InvalidateUserAsync(currentUserId);

            return new SuccessResponseResult("Tài khoản của bạn đã được vô hiệu hóa.");
        }

        public async Task<ResponseResult> Me()
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated, PermissionConstants.ErrorCodes.Unauthenticated);
            }

            var user = await _identityService.FindByIdAsync(currentUserId);
            if (user == null)
            {
                return new ErrorResponseResult(Strings.Messages.NotFound, PermissionConstants.ErrorCodes.NotFound);
            }

            var roles = await _identityService.GetRolesAsync(user.Id);
            var snapshot = await _userPermissionService.BuildUserPermissionSnapshotAsync(user.Id);
            var userModel = AuthMappings.EntityToVModel(
                user,
                roles,
                snapshot?.PermissionVersion,
                snapshot?.EffectivePermissionMasks);

            return new SuccessResponseResult(userModel, "Get profile successfully.");
        }

        public Task<ResponseResult> UpdateAvatar(long fileId)
        {
            return UpdateUserMediaAsync(
                fileId,
                (uid, path, updatedBy) => _identityService.UpdateAvatarAsync(uid, path, updatedBy),
                "Failed to update avatar.",
                "Avatar updated successfully.");
        }

        public Task<ResponseResult> UpdateCoverImage(long fileId)
        {
            return UpdateUserMediaAsync(
                fileId,
                (uid, path, updatedBy) => _identityService.UpdateCoverImageAsync(uid, path, updatedBy),
                "Failed to update cover image.",
                "Cover image updated successfully.");
        }

        private async Task<ResponseResult> UpdateUserMediaAsync(
            long fileId,
            Func<string, string, string, Task<IdentityOperationResult>> updateAction,
            string failureMessage,
            string successMessage)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated, PermissionConstants.ErrorCodes.Unauthenticated);
            }

            var user = await _identityService.FindByIdAsync(currentUserId);
            if (user == null)
            {
                return new ErrorResponseResult(Strings.Messages.NotFound, PermissionConstants.ErrorCodes.NotFound);
            }

            var file = await _fileRepository.GetByIdAsync(fileId);
            if (file == null || file.IsActive != true)
            {
                return new ErrorResponseResult("File not found in system.", PermissionConstants.ErrorCodes.NotFound);
            }

            if (!string.IsNullOrEmpty(file.CreatedBy) && !string.Equals(file.CreatedBy, currentUserId, StringComparison.Ordinal))
            {
                return new ErrorResponseResult(
                    "You are not authorized to use this file.",
                    PermissionConstants.ErrorCodes.ForbiddenInsufficientPermission);
            }

            var updateResult = await updateAction(currentUserId, file.FilePath, currentUserId);
            if (!updateResult.Succeeded)
            {
                return new ErrorResponseResult(failureMessage);
            }

            var updatedUser = await _identityService.FindByIdAsync(currentUserId) ?? user;
            var roles = await _identityService.GetRolesAsync(currentUserId);
            var snapshot = await _userPermissionService.BuildUserPermissionSnapshotAsync(currentUserId);
            return new SuccessResponseResult(
                AuthMappings.EntityToVModel(updatedUser, roles, snapshot?.PermissionVersion, snapshot?.EffectivePermissionMasks),
                successMessage);
        }

        private async Task<LoginResponse> IssueTokenPairForUserAsync(AppUser user, string successMessage)
        {
            var snapshot = await _userPermissionService.BuildUserPermissionSnapshotAsync(user.Id);
            var roles = snapshot?.ActiveRoles ?? (await _identityService.GetRolesAsync(user.Id)).ToList();

            var permissionPayload = snapshot != null
                ? new BinaryPermissionClaimPayload
                {
                    Roles = snapshot.RolePermissionMasks,
                    Direct = snapshot.DirectPermissionMasks
                }
                : null;

            var generated = _tokenService.GenerateBinaryAccessToken(
                user.Id,
                user.Email,
                user.UserName,
                roles,
                permissionPayload,
                snapshot?.PermissionVersion);

            var refreshTokenValue = _tokenService.GenerateRefreshToken();
            var refreshTokenEntity = new UserRefreshToken
            {
                UserId = user.Id,
                Token = refreshTokenValue,
                JwtId = generated.JwtId,
                IsUsed = false,
                IsRevoked = false,
                ExpiryDate = DateTime.UtcNow.Add(RefreshTokenLifetime),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = user.Id,
                IsActive = true
            };

            await _refreshTokenRepository.AddAsync(refreshTokenEntity);
            await _unitOfWork.SaveChangesAsync();

            if (snapshot != null)
            {
                await _cacheService.SetUserSnapshotAsync(user.Id, snapshot);
            }

            return new LoginResponse
            {
                IsSuccess = true,
                Message = successMessage,
                Token = generated.Token,
                RefreshToken = refreshTokenValue,
                ExpiresAtUtc = generated.ExpiresAtUtc,
                PermissionVersion = snapshot?.PermissionVersion,
                User = AuthMappings.EntityToVModel(
                    user,
                    roles,
                    snapshot?.PermissionVersion,
                    snapshot?.EffectivePermissionMasks)
            };
        }
    }
}
