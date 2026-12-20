using System.Text.RegularExpressions;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices;
using SL.Domain.VModels.Media;

namespace SL.Services.Services
{
    public class FileService : IFileService
    {
        private readonly IFileRepository _fileRepository;
        private readonly IFileStorageService _fileStorageService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        private static readonly Regex SafeSubFolderRegex = new("^[a-zA-Z0-9_-]{1,50}$", RegexOptions.Compiled);

        private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".webp", ".gif"
        };

        private static readonly HashSet<string> AllowedVideoExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".mp4", ".mov", ".webm"
        };

        private static readonly HashSet<string> DisallowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".exe", ".dll", ".bat", ".cmd", ".sh", ".php", ".asp", ".aspx", ".jsp", ".js", ".vbs", ".ps1"
        };

        private const long MaxImageSize = 15 * 1024 * 1024;
        private const long MaxVideoSize = 100 * 1024 * 1024;

        public FileService(
            IFileRepository fileRepository,
            IFileStorageService fileStorageService,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _fileRepository = fileRepository;
            _fileStorageService = fileStorageService;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<UploadFileResponse> UploadFileAsync(FileUploadInput file, string? subFolder = null)
        {
            if (file == null || file.Content == null || file.Length == 0)
            {
                throw new ArgumentException("File is empty or not provided.");
            }

            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

            if (DisallowedExtensions.Contains(extension))
            {
                throw new InvalidOperationException($"File extension '{extension}' is strictly forbidden.");
            }

            string fileType;
            if (AllowedImageExtensions.Contains(extension))
            {
                if (file.Length > MaxImageSize)
                {
                    throw new InvalidOperationException("Image file size exceeds maximum limit of 15 MB.");
                }
                fileType = "Image";
            }
            else if (AllowedVideoExtensions.Contains(extension))
            {
                if (file.Length > MaxVideoSize)
                {
                    throw new InvalidOperationException("Video file size exceeds maximum limit of 100 MB.");
                }
                fileType = "Video";
            }
            else
            {
                throw new InvalidOperationException($"Unsupported file format: '{extension}'. Only standard images and videos are supported.");
            }

            var folderName = string.IsNullOrWhiteSpace(subFolder)
                ? fileType.ToLowerInvariant()
                : subFolder.Trim();

            if (!SafeSubFolderRegex.IsMatch(folderName))
            {
                throw new ArgumentException("Invalid subfolder name. Only alphanumeric characters, hyphens, and underscores are allowed.");
            }

            var stored = await _fileStorageService.SaveFileAsync(file.Content, file.FileName, folderName);

            var sysFile = new SysFile
            {
                FileName = Path.GetFileName(file.FileName),
                FilePath = stored.RelativePath,
                FileType = fileType,
                MimeType = file.ContentType,
                FileSize = file.Length,
                StorageProvider = stored.StorageProvider,
                Width = stored.Width,
                Height = stored.Height,
                CreatedBy = _currentUser.UserId,
                CreatedDate = DateTime.UtcNow,
                IsActive = true
            };

            await _fileRepository.AddAsync(sysFile);
            await _unitOfWork.SaveChangesAsync();

            return new UploadFileResponse
            {
                FileId = sysFile.Id,
                FileName = sysFile.FileName,
                FilePath = sysFile.FilePath,
                FileUrl = stored.FullUrl,
                FileType = sysFile.FileType,
                MimeType = sysFile.MimeType,
                FileSize = sysFile.FileSize,
                CreatedDate = sysFile.CreatedDate
            };
        }

        public async Task<UploadMultipleFilesResponse> UploadMultipleFilesAsync(List<FileUploadInput> files, string? subFolder = null)
        {
            var response = new UploadMultipleFilesResponse();

            if (files == null || files.Count == 0)
            {
                response.IsSuccess = false;
                response.Message = "No files were uploaded.";
                return response;
            }

            foreach (var file in files)
            {
                try
                {
                    var uploaded = await UploadFileAsync(file, subFolder);
                    response.Files.Add(uploaded);
                }
                catch (Exception)
                {
                    // Tiếp tục các file khác nếu 1 file lỗi
                }
            }

            response.TotalUploaded = response.Files.Count;
            response.IsSuccess = response.TotalUploaded > 0;
            response.Message = $"Uploaded {response.TotalUploaded}/{files.Count} files successfully.";
            return response;
        }

        public async Task<bool> DeleteFileAsync(long fileId)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                throw new UnauthorizedAccessException("User is not authenticated.");
            }

            var sysFile = await _fileRepository.GetByIdAsync(fileId);
            if (sysFile == null)
            {
                return false;
            }

            if (!string.Equals(sysFile.CreatedBy, currentUserId, StringComparison.Ordinal))
            {
                throw new UnauthorizedAccessException("You are not authorized to delete this file.");
            }

            await _fileStorageService.DeletePhysicalFileAsync(sysFile.FilePath);

            _fileRepository.Remove(sysFile);
            await _unitOfWork.SaveChangesAsync();
            return true;
        }
    }
}
