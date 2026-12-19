using Microsoft.AspNetCore.Mvc;
using SL.Domain.Common.Constants;
using SL.Domain.Enums;
using SL.Domain.IServices;
using SL.Domain.VModels.Media;
using SL.WebApi.Attributes;
using SL.WebApi.Models.Media;

namespace SL.WebApi.Controllers
{
    [Route(Strings.ActionRoute)]
    [ApiController]
    public class FileController : ControllerBase
    {
        private readonly IFileService _fileService;

        public FileController(IFileService fileService)
        {
            _fileService = fileService;
        }

        [HttpPost]
        [BinaryAuthorize(PermissionConstants.Functions.Files, ActionType.Create)]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult<UploadFileResponse>> Upload([FromForm] UploadFileRequest request)
        {
            try
            {
                if (request.File == null)
                {
                    return BadRequest(new { message = "File is empty or not provided." });
                }

                await using var stream = request.File.OpenReadStream();
                var input = new FileUploadInput
                {
                    Content = stream,
                    FileName = request.File.FileName,
                    ContentType = request.File.ContentType,
                    Length = request.File.Length
                };

                var result = await _fileService.UploadFileAsync(input, request.SubFolder);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "An error occurred while uploading file: " + ex.Message });
            }
        }

        [HttpPost]
        [BinaryAuthorize(PermissionConstants.Functions.Files, ActionType.Create)]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult<UploadMultipleFilesResponse>> UploadMultiple([FromForm] UploadMultipleFilesRequest request)
        {
            var streams = new List<Stream>();
            try
            {
                var inputs = new List<FileUploadInput>();
                if (request.Files != null)
                {
                    foreach (var file in request.Files)
                    {
                        var stream = file.OpenReadStream();
                        streams.Add(stream);
                        inputs.Add(new FileUploadInput
                        {
                            Content = stream,
                            FileName = file.FileName,
                            ContentType = file.ContentType,
                            Length = file.Length
                        });
                    }
                }

                var result = await _fileService.UploadMultipleFilesAsync(inputs, request.SubFolder);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "An error occurred while uploading files: " + ex.Message });
            }
            finally
            {
                foreach (var stream in streams)
                {
                    await stream.DisposeAsync();
                }
            }
        }

        [HttpDelete("{fileId}")]
        [BinaryAuthorize(PermissionConstants.Functions.Files, ActionType.Delete)]
        public async Task<IActionResult> Delete(long fileId)
        {
            try
            {
                var success = await _fileService.DeleteFileAsync(fileId);
                if (!success)
                {
                    return NotFound(new { message = "File not found." });
                }

                return Ok(new { message = "File deleted successfully." });
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { message = ex.Message });
            }
        }
    }
}
