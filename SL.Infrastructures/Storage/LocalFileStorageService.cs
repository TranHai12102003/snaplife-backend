using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using SL.Domain.Interfaces.Services;

namespace SL.Infrastructures.Storage
{
    public class LocalFileStorageService : IFileStorageService
    {
        private readonly IWebHostEnvironment _env;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public LocalFileStorageService(
            IWebHostEnvironment env,
            IHttpContextAccessor httpContextAccessor)
        {
            _env = env;
            _httpContextAccessor = httpContextAccessor;
        }

        private string GetWebRoot()
        {
            return string.IsNullOrEmpty(_env.WebRootPath)
                ? Path.Combine(_env.ContentRootPath, "wwwroot")
                : _env.WebRootPath;
        }

        public async Task<StoredFileResult> SaveFileAsync(Stream content, string fileName, string subFolder, CancellationToken ct = default)
        {
            var extension = Path.GetExtension(fileName).ToLowerInvariant();
            var datePath = Path.Combine("uploads", subFolder, DateTime.UtcNow.ToString("yyyy"), DateTime.UtcNow.ToString("MM"));

            var webRoot = Path.GetFullPath(GetWebRoot());
            var absoluteTargetDir = Path.GetFullPath(Path.Combine(webRoot, datePath));

            if (!absoluteTargetDir.StartsWith(webRoot, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Target upload path escapes web root.");
            }

            if (!Directory.Exists(absoluteTargetDir))
            {
                Directory.CreateDirectory(absoluteTargetDir);
            }

            var uniqueFileName = $"{Guid.NewGuid():N}_{DateTime.UtcNow.Ticks}{extension}";
            var absoluteFilePath = Path.Combine(absoluteTargetDir, uniqueFileName);

            using (var stream = new FileStream(absoluteFilePath, FileMode.Create))
            {
                await content.CopyToAsync(stream, ct);
            }

            var relativePath = "/" + Path.Combine(datePath, uniqueFileName).Replace("\\", "/");

            var request = _httpContextAccessor.HttpContext?.Request;
            var baseUrl = request != null ? $"{request.Scheme}://{request.Host}" : string.Empty;
            var fullUrl = $"{baseUrl}{relativePath}";

            return new StoredFileResult(relativePath, fullUrl);
        }

        public Task DeletePhysicalFileAsync(string relativePath, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(relativePath)) return Task.CompletedTask;

            var webRoot = Path.GetFullPath(GetWebRoot());
            var relativeClean = relativePath.TrimStart('/').Replace("/", Path.DirectorySeparatorChar.ToString());
            var absolutePath = Path.GetFullPath(Path.Combine(webRoot, relativeClean));

            if (!absolutePath.StartsWith(webRoot, StringComparison.OrdinalIgnoreCase))
            {
                return Task.CompletedTask;
            }

            if (File.Exists(absolutePath))
            {
                try
                {
                    File.Delete(absolutePath);
                }
                catch
                {
                    // Ignore physical deletion failures when file is locked
                }
            }

            return Task.CompletedTask;
        }
    }
}
