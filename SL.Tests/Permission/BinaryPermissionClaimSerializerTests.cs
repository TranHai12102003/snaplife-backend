using SL.Domain.Security;
using Xunit;

namespace SL.Tests.Permission
{
    public class BinaryPermissionClaimSerializerTests
    {
        [Fact]
        public void SerializeAndTryDeserialize_ShouldRoundTripInlinePayload()
        {
            var roles = new Dictionary<string, Dictionary<string, long>>
            {
                ["Member"] = new() { ["POSTS"] = 15, ["EXPENSES"] = 143 }
            };
            var direct = new Dictionary<string, long>
            {
                ["USERS"] = 1
            };

            var json = BinaryPermissionClaimSerializer.Serialize(roles, direct);
            var ok = BinaryPermissionClaimSerializer.TryDeserialize(json, out var payload);

            Assert.True(ok);
            Assert.NotNull(payload);
            Assert.False(payload!.IsCacheBacked);
            Assert.Equal(15L, payload.Roles["Member"]["POSTS"]);
            Assert.Equal(143L, payload.Roles["Member"]["EXPENSES"]);
            Assert.Equal(1L, payload.Direct["USERS"]);
        }

        [Fact]
        public void Serialize_WhenExceedingMaxInlineBytes_ShouldSwitchToCacheMode()
        {
            var roles = new Dictionary<string, Dictionary<string, long>>
            {
                ["Administrator"] = new()
                {
                    ["POSTS"] = 511,
                    ["EXPENSES"] = 511,
                    ["SQUADS"] = 511,
                    ["USERS"] = 511
                }
            };

            var json = BinaryPermissionClaimSerializer.Serialize(roles, new Dictionary<string, long>(), maxInlineBytes: 24);
            var ok = BinaryPermissionClaimSerializer.TryDeserialize(json, out var payload);

            Assert.True(ok);
            Assert.NotNull(payload);
            Assert.True(payload!.IsCacheBacked);
            Assert.Empty(payload.Roles);
            Assert.Empty(payload.Direct);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("{invalid json")]
        [InlineData("[]")]
        [InlineData("{\"r\":{\"Member\":{\"POSTS\":-5}}}")]
        [InlineData("{\"m\":\"unknown\"}")]
        public void TryDeserialize_ShouldFailClosedOnInvalidPayloads(string? raw)
        {
            var ok = BinaryPermissionClaimSerializer.TryDeserialize(raw, out var payload);

            Assert.False(ok);
            Assert.Null(payload);
        }
    }
}
