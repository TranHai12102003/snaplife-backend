namespace SL.Domain.Configurations
{
    public class UploadPathConfiguration
    {
        public string? ImageUrl { get; set; }
        public string FileUrl { get; set; } = null!;
        public int ChunkSize { get; set; }
    }

    public class JwtSettings
    {
        public const string SectionName = "Jwt";
        public string Key { get; set; } = "4335d179-a729-489c-82ec-b5ccd05a10f5";
        public string Issuer { get; set; } = "SnapLife";
        public string Audience { get; set; } = "SnapLifeUsers";
        public string Subject { get; set; } = "JWT Login";
        public int ExpiryMinutes { get; set; } = 360;
    }

    public class MemmoryObjectContainer
    {
        public Dictionary<string, string> Values { get; set; } = [];
    }

    public class AppMemmoryCacheOptions
    {
        public int OTPConfirmEmailExpiryMinutes { get; set; }
    }

    public class CloudinarySettings
    {
        public const string SectionName = "Cloudinary";
        public string CloudName { get; set; } = string.Empty;
        public string ApiKey { get; set; } = string.Empty;
        public string ApiSecret { get; set; } = string.Empty;
        public string BaseFolder { get; set; } = "snaplife";

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(CloudName) &&
            !string.IsNullOrWhiteSpace(ApiKey) &&
            !string.IsNullOrWhiteSpace(ApiSecret);
    }
}
