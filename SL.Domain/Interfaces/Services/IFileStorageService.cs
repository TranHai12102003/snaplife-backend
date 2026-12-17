namespace SL.Domain.Interfaces.Services
{
    public record StoredFileResult(string RelativePath, string FullUrl);

    public interface IFileStorageService
    {
        Task<StoredFileResult> SaveFileAsync(Stream content, string fileName, string subFolder, CancellationToken ct = default);
        Task DeletePhysicalFileAsync(string relativePath, CancellationToken ct = default);
    }
}
