using Moq;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.VModels.Media;
using SL.Services.Services;
using Xunit;

namespace SL.Tests.Services
{
    public class FileServiceTests
    {
        private readonly Mock<IFileRepository> _fileRepoMock = new();
        private readonly Mock<IFileStorageService> _storageMock = new();
        private readonly Mock<IUnitOfWork> _uowMock = new();
        private readonly Mock<ICurrentUserService> _currentUserMock = new();

        private FileService CreateSut() => new(
            _fileRepoMock.Object,
            _storageMock.Object,
            _uowMock.Object,
            _currentUserMock.Object);

        [Theory]
        [InlineData("malware.exe")]
        [InlineData("script.sh")]
        [InlineData("payload.ps1")]
        public async Task UploadFileAsync_WithDisallowedExtension_ThrowsInvalidOperationException(string fileName)
        {
            var input = new FileUploadInput
            {
                Content = new MemoryStream(new byte[] { 1, 2, 3 }),
                FileName = fileName,
                ContentType = "application/octet-stream",
                Length = 3
            };

            var sut = CreateSut();
            await Assert.ThrowsAsync<InvalidOperationException>(() => sut.UploadFileAsync(input, "snaps"));
        }

        [Theory]
        [InlineData("../../etc")]
        [InlineData("snaps/../../hack")]
        [InlineData("..\\windows")]
        public async Task UploadFileAsync_WithPathTraversalSubFolder_ThrowsArgumentException(string unsafeSubFolder)
        {
            var input = new FileUploadInput
            {
                Content = new MemoryStream(new byte[] { 1, 2, 3 }),
                FileName = "photo.jpg",
                ContentType = "image/jpeg",
                Length = 3
            };

            var sut = CreateSut();
            await Assert.ThrowsAsync<ArgumentException>(() => sut.UploadFileAsync(input, unsafeSubFolder));
            _storageMock.Verify(x => x.SaveFileAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task DeleteFileAsync_WhenNotOwner_ThrowsUnauthorizedAccessException()
        {
            _currentUserMock.Setup(x => x.UserId).Returns("user-other");
            _fileRepoMock.Setup(x => x.GetByIdAsync(55))
                .ReturnsAsync(new SysFile { Id = 55, CreatedBy = "user-owner", FilePath = "/uploads/snaps/a.jpg" });

            var sut = CreateSut();
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sut.DeleteFileAsync(55));
            _storageMock.Verify(x => x.DeletePhysicalFileAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }
    }
}
