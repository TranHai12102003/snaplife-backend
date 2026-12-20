using System.Text.RegularExpressions;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SL.Domain.Configurations;
using SL.Domain.Interfaces.Services;

namespace SL.Infrastructures.Storage
{
    public class CloudinaryFileStorageService : IFileStorageService
    {
        private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".mp4", ".mov", ".webm"
        };

        private static readonly Regex CloudinaryVersionedPathRegex = new(
            @"^/[^/]+/(?<resourceType>image|video|raw)/upload/(?:.*/)?v\d+/(?<publicId>.+)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex CloudinaryUnversionedPathRegex = new(
            @"^/[^/]+/(?<resourceType>image|video|raw)/upload/(?<publicId>.+)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private readonly Cloudinary _cloudinary;
        private readonly string _baseFolder;
        private readonly LocalFileStorageService _localFallback;
        private readonly ILogger<CloudinaryFileStorageService> _logger;

        public CloudinaryFileStorageService(
            IOptions<CloudinarySettings> options,
            LocalFileStorageService localFallback,
            ILogger<CloudinaryFileStorageService> logger)
        {
            var settings = options.Value ?? throw new InvalidOperationException("Cloudinary settings are missing.");
            if (!settings.IsConfigured)
            {
                throw new InvalidOperationException("Cloudinary credentials (CloudName, ApiKey, ApiSecret) must be configured.");
            }

            var account = new Account(settings.CloudName.Trim(), settings.ApiKey.Trim(), settings.ApiSecret.Trim());
            _cloudinary = new Cloudinary(account)
            {
                Api = { Secure = true }
            };
            _baseFolder = string.IsNullOrWhiteSpace(settings.BaseFolder)
                ? "snaplife"
                : settings.BaseFolder.Trim().Trim('/');
            _localFallback = localFallback;
            _logger = logger;
        }

        public async Task<StoredFileResult> SaveFileAsync(Stream content, string fileName, string subFolder, CancellationToken ct = default)
        {
            var extension = Path.GetExtension(fileName).ToLowerInvariant();
            var safeSubFolder = string.IsNullOrWhiteSpace(subFolder) ? "misc" : subFolder.Trim().Trim('/');
            var folderPath = $"{_baseFolder}/{safeSubFolder}/{DateTime.UtcNow:yyyy}/{DateTime.UtcNow:MM}";
            var publicId = $"{Guid.NewGuid():N}_{DateTime.UtcNow.Ticks}";
            var fileDescription = new FileDescription(fileName, content);

            UploadResult uploadResult;
            int? width = null;
            int? height = null;

            if (VideoExtensions.Contains(extension))
            {
                var videoParams = new VideoUploadParams
                {
                    File = fileDescription,
                    Folder = folderPath,
                    PublicId = publicId,
                    UseFilename = false,
                    UniqueFilename = false,
                    Overwrite = false
                };
                var videoResult = await _cloudinary.UploadAsync(videoParams, ct);
                uploadResult = videoResult;
                if (videoResult.Width > 0) width = videoResult.Width;
                if (videoResult.Height > 0) height = videoResult.Height;
            }
            else
            {
                var imageParams = new ImageUploadParams
                {
                    File = fileDescription,
                    Folder = folderPath,
                    PublicId = publicId,
                    UseFilename = false,
                    UniqueFilename = false,
                    Overwrite = false,
                    Transformation = new Transformation().Width(1920).Crop("limit").Quality("auto")
                };
                var imageResult = await _cloudinary.UploadAsync(imageParams, ct);
                uploadResult = imageResult;
                if (imageResult.Width > 0) width = imageResult.Width;
                if (imageResult.Height > 0) height = imageResult.Height;
            }

            if (uploadResult.Error != null)
            {
                _logger.LogError("Cloudinary upload failed for {FileName}: {Error}", fileName, uploadResult.Error.Message);
                throw new InvalidOperationException($"Cloudinary upload failed: {uploadResult.Error.Message}");
            }

            var secureUrl = uploadResult.SecureUrl?.ToString() ?? uploadResult.Url?.ToString();
            if (string.IsNullOrWhiteSpace(secureUrl))
            {
                throw new InvalidOperationException("Cloudinary upload succeeded but did not return a URL.");
            }

            return new StoredFileResult(secureUrl, secureUrl, "Cloudinary", width, height);
        }

        public async Task DeletePhysicalFileAsync(string relativePath, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                return;
            }

            if (!TryExtractPublicId(relativePath, out var publicId, out var resourceType))
            {
                // Safely fall back to deleting legacy local files (/uploads/...) when present
                if (relativePath.StartsWith("/", StringComparison.Ordinal))
                {
                    await _localFallback.DeletePhysicalFileAsync(relativePath, ct);
                }
                return;
            }

            try
            {
                var deletionParams = new DeletionParams(publicId)
                {
                    ResourceType = resourceType,
                    Invalidate = true
                };
                var result = await _cloudinary.DestroyAsync(deletionParams);
                if (result.Error != null)
                {
                    _logger.LogWarning("Cloudinary destroy returned error for {PublicId}: {Error}", publicId, result.Error.Message);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to delete Cloudinary asset {PublicId}", publicId);
            }
        }

        public static bool TryExtractPublicId(string url, out string publicId, out ResourceType resourceType)
        {
            publicId = string.Empty;
            resourceType = ResourceType.Image;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                return false;
            }

            if (!uri.Host.EndsWith("cloudinary.com", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var match = CloudinaryVersionedPathRegex.Match(uri.AbsolutePath);
            if (!match.Success)
            {
                match = CloudinaryUnversionedPathRegex.Match(uri.AbsolutePath);
            }

            if (!match.Success)
            {
                return false;
            }

            var typeValue = match.Groups["resourceType"].Value;
            resourceType = typeValue.Equals("video", StringComparison.OrdinalIgnoreCase)
                ? ResourceType.Video
                : typeValue.Equals("raw", StringComparison.OrdinalIgnoreCase)
                    ? ResourceType.Raw
                    : ResourceType.Image;

            var rawPublicId = Uri.UnescapeDataString(match.Groups["publicId"].Value).TrimStart('/');
            var lastSlash = rawPublicId.LastIndexOf('/');
            var lastDot = rawPublicId.LastIndexOf('.');
            if (lastDot > lastSlash)
            {
                rawPublicId = rawPublicId[..lastDot];
            }

            if (string.IsNullOrWhiteSpace(rawPublicId))
            {
                return false;
            }

            publicId = rawPublicId;
            return true;
        }
    }
}
