using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SL.Domain.Security
{
    /// <summary>
    /// Strict fail-closed serializer/deserializer shared between JwtTokenService and BinaryAuthorizationFilter.
    /// </summary>
    public static class BinaryPermissionClaimSerializer
    {
        public const int DefaultMaxInlineBytes = 4096;

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNamingPolicy = null,
            WriteIndented = false,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public static string Serialize(
            Dictionary<string, Dictionary<string, long>> rolePermissionMasks,
            Dictionary<string, long> directPermissionMasks,
            int maxInlineBytes = DefaultMaxInlineBytes)
        {
            var payload = new BinaryPermissionClaimPayload
            {
                Roles = rolePermissionMasks,
                Direct = directPermissionMasks,
                Mode = null
            };

            var json = JsonSerializer.Serialize(payload, SerializerOptions);
            if (Encoding.UTF8.GetByteCount(json) > maxInlineBytes)
            {
                var cacheFallback = new BinaryPermissionClaimPayload
                {
                    Roles = new Dictionary<string, Dictionary<string, long>>(),
                    Direct = new Dictionary<string, long>(),
                    Mode = BinaryPermissionClaimPayload.CacheMode
                };
                return JsonSerializer.Serialize(cacheFallback, SerializerOptions);
            }

            return json;
        }

        /// <summary>
        /// Strictly deserializes and validates a "bp" JWT claim value.
        /// Returns false (fail-closed) on null, malformed JSON, negative masks, or unknown modes.
        /// </summary>
        public static bool TryDeserialize(string? rawJson, out BinaryPermissionClaimPayload? payload)
        {
            payload = null;
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                return false;
            }

            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                {
                    return false;
                }

                string? mode = null;
                if (doc.RootElement.TryGetProperty("m", out var modeProp))
                {
                    if (modeProp.ValueKind != JsonValueKind.String)
                    {
                        return false;
                    }

                    mode = modeProp.GetString();
                    if (!string.Equals(mode, BinaryPermissionClaimPayload.InlineMode, StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(mode, BinaryPermissionClaimPayload.CacheMode, StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }

                var roles = new Dictionary<string, Dictionary<string, long>>(StringComparer.OrdinalIgnoreCase);
                if (doc.RootElement.TryGetProperty("r", out var rolesProp))
                {
                    if (rolesProp.ValueKind != JsonValueKind.Object)
                    {
                        return false;
                    }

                    foreach (var roleEntry in rolesProp.EnumerateObject())
                    {
                        if (string.IsNullOrWhiteSpace(roleEntry.Name) || roleEntry.Value.ValueKind != JsonValueKind.Object)
                        {
                            return false;
                        }

                        var fnMap = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                        foreach (var fnEntry in roleEntry.Value.EnumerateObject())
                        {
                            if (string.IsNullOrWhiteSpace(fnEntry.Name) ||
                                fnEntry.Value.ValueKind != JsonValueKind.Number ||
                                !fnEntry.Value.TryGetInt64(out var mask) ||
                                mask < 0)
                            {
                                return false;
                            }

                            fnMap[fnEntry.Name.Trim().ToUpperInvariant()] = mask;
                        }

                        roles[roleEntry.Name.Trim()] = fnMap;
                    }
                }

                var direct = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                if (doc.RootElement.TryGetProperty("u", out var directProp))
                {
                    if (directProp.ValueKind != JsonValueKind.Object)
                    {
                        return false;
                    }

                    foreach (var fnEntry in directProp.EnumerateObject())
                    {
                        if (string.IsNullOrWhiteSpace(fnEntry.Name) ||
                            fnEntry.Value.ValueKind != JsonValueKind.Number ||
                            !fnEntry.Value.TryGetInt64(out var mask) ||
                            mask < 0)
                        {
                            return false;
                        }

                        direct[fnEntry.Name.Trim().ToUpperInvariant()] = mask;
                    }
                }

                payload = new BinaryPermissionClaimPayload
                {
                    Roles = roles,
                    Direct = direct,
                    Mode = mode
                };
                return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }
    }
}
