using SL.Domain.VModels.Media;

namespace SL.Domain.IServices
{
    public interface IFileService
    {
        Task<UploadFileResponse> UploadFileAsync(FileUploadInput file, string? subFolder = null);
        Task<UploadMultipleFilesResponse> UploadMultipleFilesAsync(List<FileUploadInput> files, string? subFolder = null);
        Task<bool> DeleteFileAsync(long fileId);
    }
}
