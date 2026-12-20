using CloudinaryDotNet.Actions;
using SL.Infrastructures.Storage;
using Xunit;

namespace SL.Tests.Services
{
    public class CloudinaryFileStorageServiceTests
    {
        [Theory]
        [InlineData(
            "https://res.cloudinary.com/demo-cloud/image/upload/v1734700000/snaplife/snaps/2026/12/abc123_999.jpg",
            "snaplife/snaps/2026/12/abc123_999",
            ResourceType.Image)]
        [InlineData(
            "https://res.cloudinary.com/demo-cloud/image/upload/w_1920,c_limit,q_auto/v1734700000/snaplife/avatars/2026/12/user_1.webp",
            "snaplife/avatars/2026/12/user_1",
            ResourceType.Image)]
        [InlineData(
            "https://res.cloudinary.com/demo-cloud/video/upload/v1734700000/snaplife/chat/2026/12/clip_1.mp4",
            "snaplife/chat/2026/12/clip_1",
            ResourceType.Video)]
        [InlineData(
            "https://res.cloudinary.com/demo-cloud/image/upload/snaplife/snaps/2026/12/no_version.png",
            "snaplife/snaps/2026/12/no_version",
            ResourceType.Image)]
        public void TryExtractPublicId_ShouldParseValidCloudinaryUrls(
            string url,
            string expectedPublicId,
            ResourceType expectedType)
        {
            var success = CloudinaryFileStorageService.TryExtractPublicId(url, out var publicId, out var resourceType);

            Assert.True(success);
            Assert.Equal(expectedPublicId, publicId);
            Assert.Equal(expectedType, resourceType);
        }

        [Theory]
        [InlineData("/uploads/snaps/2026/12/local_file.jpg")]
        [InlineData("https://example.com/images/photo.jpg")]
        [InlineData("")]
        public void TryExtractPublicId_ShouldIgnoreNonCloudinaryPaths(string url)
        {
            var success = CloudinaryFileStorageService.TryExtractPublicId(url, out var publicId, out _);

            Assert.False(success);
            Assert.Equal(string.Empty, publicId);
        }
    }
}

