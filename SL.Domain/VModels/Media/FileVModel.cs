namespace SL.Domain.VModels.Media
{
    public class FileUploadInput
    {
        public Stream Content { get; set; } = null!;
        public string FileName { get; set; } = null!;
        public string ContentType { get; set; } = string.Empty;
        public long Length { get; set; }
    }

    public class UploadFileResponse
    {
        public long FileId { get; set; }
        public string FileName { get; set; } = null!;
        public string FilePath { get; set; } = null!;
        public string FileUrl { get; set; } = null!;
        public string? FileType { get; set; }
        public string? MimeType { get; set; }
        public long? FileSize { get; set; }
        public DateTime? CreatedDate { get; set; }
    }

    public class UploadMultipleFilesResponse
    {
        public bool IsSuccess { get; set; } = true;
        public string? Message { get; set; }
        public int TotalUploaded { get; set; }
        public List<UploadFileResponse> Files { get; set; } = new List<UploadFileResponse>();
    }

    public class UpdateAvatarRequest
    {
        public long FileId { get; set; }
    }

    public class UpdateCoverRequest
    {
        public long FileId { get; set; }
    }
}
