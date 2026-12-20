namespace SL.Domain.Interfaces.Services
{
    public record StoredFileResult(
        string RelativePath,
        string FullUrl,
        string StorageProvider = "Local",
        int? Width = null,
        int? Height = null);

    public interface IFileStorageService
    {
        Task<StoredFileResult> SaveFileAsync(Stream content, string fileName, string subFolder, CancellationToken ct = default);
        Task DeletePhysicalFileAsync(string relativePath, CancellationToken ct = default);
    }
}
