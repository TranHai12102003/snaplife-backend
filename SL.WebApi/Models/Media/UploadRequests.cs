using Microsoft.AspNetCore.Http;

namespace SL.WebApi.Models.Media
{
    public class UploadFileRequest
    {
        public IFormFile File { get; set; } = null!;
        public string? SubFolder { get; set; }
    }

    public class UploadMultipleFilesRequest
    {
        public List<IFormFile> Files { get; set; } = new List<IFormFile>();
        public string? SubFolder { get; set; }
    }
}
