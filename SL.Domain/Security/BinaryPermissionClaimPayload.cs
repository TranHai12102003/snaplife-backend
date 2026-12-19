using System.Text.Json.Serialization;

namespace SL.Domain.Security
{
    /// <summary>
    /// Compact structured payload embedded into JWT claim "bp".
    /// Preserves Role attribution ("r") and User Direct Permissions ("u") separately so
    /// [BinaryAuthorize(..., RoleName = "Administrator")] and Effective OR checks work in O(1).
    /// </summary>
    public sealed class BinaryPermissionClaimPayload
    {
        public const string InlineMode = "inline";
        public const string CacheMode = "cache";

        [JsonPropertyName("r")]
        public Dictionary<string, Dictionary<string, long>> Roles { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        [JsonPropertyName("u")]
        public Dictionary<string, long> Direct { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        [JsonPropertyName("m")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Mode { get; set; }

        [JsonIgnore]
        public bool IsCacheBacked => string.Equals(Mode, CacheMode, StringComparison.OrdinalIgnoreCase);
    }
}
