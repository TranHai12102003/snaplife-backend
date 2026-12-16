using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices.ISysServices;
using SL.Domain.VModels.SysVModels;
using SL.Services.Mappings;

namespace SL.Services.Services.SysServices
{
    public class AuthService : IAuthService
    {
        private readonly IIdentityService _identityService;
        private readonly ITokenService _tokenService;
        private readonly IFileRepository _fileRepository;
        private readonly ICurrentUserService _currentUser;

        public AuthService(
            IIdentityService identityService,
            ITokenService tokenService,
            IFileRepository fileRepository,
            ICurrentUserService currentUser)
        {
            _identityService = identityService;
            _tokenService = tokenService;
            _fileRepository = fileRepository;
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
                    Message = Strings.Messages.NotFoundEmail
                };
            }

            if (user.IsActive != true)
            {
                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = Strings.Messages.InActiveAccount
                };
            }

            var isPasswordValid = await _identityService.CheckPasswordAsync(user.Id, model.Password);
            if (!isPasswordValid)
            {
                return new LoginResponse
                {
                    IsSuccess = false,
                    Message = Strings.Messages.InValidPasswword
                };
            }

            var roles = await _identityService.GetRolesAsync(user.Id);
            var token = _tokenService.GenerateAccessToken(user.Id, user.Email, user.UserName, roles);

            return new LoginResponse
            {
                IsSuccess = true,
                Message = "Login successfully.",
                Token = token,
                User = AuthMappings.EntityToVModel(user, roles)
            };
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

            return new RegisterResponse
            {
                IsSuccess = true,
                Message = Strings.Messages.RegistrationSuccessful,
                User = AuthMappings.EntityToVModel(createdUser, roles)
            };
        }

        public async Task<ResponseResult> Me()
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated);
            }

            var user = await _identityService.FindByIdAsync(currentUserId);
            if (user == null)
            {
                return new ErrorResponseResult(Strings.Messages.NotFound);
            }

            var roles = await _identityService.GetRolesAsync(user.Id);
            var userModel = AuthMappings.EntityToVModel(user, roles);

            return new SuccessResponseResult(userModel, "Get profile successfully.");
        }

        public async Task<ResponseResult> UpdateAvatar(long fileId)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated);
            }

            var user = await _identityService.FindByIdAsync(currentUserId);
            if (user == null)
            {
                return new ErrorResponseResult(Strings.Messages.NotFound);
            }

            var file = await _fileRepository.GetByIdAsync(fileId);
            if (file == null)
            {
                return new ErrorResponseResult("File not found in system.");
            }

            var updateResult = await _identityService.UpdateAvatarAsync(currentUserId, file.FilePath, currentUserId);
            if (!updateResult.Succeeded)
            {
                return new ErrorResponseResult("Failed to update avatar.");
            }

            var updatedUser = await _identityService.FindByIdAsync(currentUserId) ?? user;
            var roles = await _identityService.GetRolesAsync(currentUserId);
            return new SuccessResponseResult(AuthMappings.EntityToVModel(updatedUser, roles), "Avatar updated successfully.");
        }

        public async Task<ResponseResult> UpdateCoverImage(long fileId)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated);
            }

            var user = await _identityService.FindByIdAsync(currentUserId);
            if (user == null)
            {
                return new ErrorResponseResult(Strings.Messages.NotFound);
            }

            var file = await _fileRepository.GetByIdAsync(fileId);
            if (file == null)
            {
                return new ErrorResponseResult("File not found in system.");
            }

            var updateResult = await _identityService.UpdateCoverImageAsync(currentUserId, file.FilePath, currentUserId);
            if (!updateResult.Succeeded)
            {
                return new ErrorResponseResult("Failed to update cover image.");
            }

            var updatedUser = await _identityService.FindByIdAsync(currentUserId) ?? user;
            var roles = await _identityService.GetRolesAsync(currentUserId);
            return new SuccessResponseResult(AuthMappings.EntityToVModel(updatedUser, roles), "Cover image updated successfully.");
        }
    }
}
