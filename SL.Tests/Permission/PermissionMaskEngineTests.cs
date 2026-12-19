using SL.Domain.Common.Constants;
using SL.Domain.Engine;
using SL.Domain.Enums;
using Xunit;

namespace SL.Tests.Permission
{
    public class PermissionMaskEngineTests
    {
        private readonly IPermissionMaskEngine _engine = new PermissionMaskEngine();

        [Theory]
        [InlineData(1, true)]
        [InlineData(2, true)]
        [InlineData(4, true)]
        [InlineData(8, true)]
        [InlineData(256, true)]
        [InlineData(1L << 61, true)]
        [InlineData(0, false)]
        [InlineData(-1, false)]
        [InlineData(3, false)]
        [InlineData(6, false)]
        public void IsSingleBit_ShouldIdentifyPowersOfTwo(long value, bool expected)
        {
            Assert.Equal(expected, _engine.IsSingleBit(value));
        }

        [Fact]
        public void ActionType_CreateAndDelete_ShouldBeDistinctBits()
        {
            Assert.Equal(1L, (long)ActionType.View);
            Assert.Equal(2L, (long)ActionType.Create);
            Assert.Equal(4L, (long)ActionType.Edit);
            Assert.Equal(8L, (long)ActionType.Delete);

            var createOnlyMask = _engine.ComputeMask(ActionType.View, ActionType.Create);
            Assert.True(_engine.HasPermission(createOnlyMask, ActionType.View));
            Assert.True(_engine.HasPermission(createOnlyMask, ActionType.Create));
            Assert.False(_engine.HasPermission(createOnlyMask, ActionType.Delete));
            Assert.False(_engine.HasPermission(createOnlyMask, ActionType.Edit));
        }

        [Fact]
        public void ExtractBits_ShouldDecomposeMaskInAscendingOrder()
        {
            var mask = _engine.ComputeMask(ActionType.View, ActionType.Create, ActionType.Delete, ActionType.Lock);
            var bits = _engine.ExtractBits(mask);

            Assert.Equal([1L, 2L, 8L, 256L], bits);
        }

        [Fact]
        public void ValidateMask_ShouldRejectUnsupportedActionBits()
        {
            var supportedMask = _engine.ComputeMask(ActionType.View, ActionType.Create, ActionType.Delete); // 11
            var requestedMask = _engine.ComputeMask(ActionType.View, ActionType.Edit, ActionType.Lock);     // 261

            var result = _engine.ValidateMask(requestedMask, supportedMask);

            Assert.False(result.IsValid);
            Assert.Equal([4L, 256L], result.UnsupportedBits);
            Assert.Equal(260L, result.UnsupportedMask);
        }

        [Fact]
        public void CombineGrantOnly_ShouldMergeRolesAndDirectMaskWithBitwiseOr()
        {
            var memberMask = _engine.ComputeMask(ActionType.View, ActionType.Create); // 3
            var modMask = _engine.ComputeMask(ActionType.View, ActionType.Delete);    // 9
            var directMask = (long)ActionType.Lock;                                   // 256

            var effective = _engine.CombineGrantOnly([memberMask, modMask], directMask);

            Assert.Equal(267L, effective);
            Assert.True(_engine.HasPermission(effective, ActionType.Create));
            Assert.True(_engine.HasPermission(effective, ActionType.Delete));
            Assert.True(_engine.HasPermission(effective, ActionType.Lock));
            Assert.False(_engine.HasPermission(effective, ActionType.Edit));
        }

        [Fact]
        public void CombineForRoleScope_WhenNotInRole_ShouldFailClosedToZero()
        {
            var effective = _engine.CombineForRoleScope(specificRoleMask: null, userDirectMask: 511L, includeUserDirect: true);
            Assert.Equal(0L, effective);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(-5, 1)]
        [InlineData(15, 0)]
        [InlineData(15, -1)]
        public void HasPermission_ShouldFailClosedOnNonPositiveInputs(long granted, long required)
        {
            Assert.False(_engine.HasPermission(granted, required));
        }

        [Fact]
        public void GroupActionType_DefaultPresets_ShouldEnforceHierarchy()
        {
            var memberMask = (long)GroupActionType.MemberDefault;
            var adminMask = (long)GroupActionType.AdminDefault;
            var ownerMask = (long)GroupActionType.OwnerDefault;

            Assert.True(_engine.HasGroupPermission(memberMask, GroupActionType.PostSnap));
            Assert.False(_engine.HasGroupPermission(memberMask, GroupActionType.RemoveMembers));

            Assert.True(_engine.HasGroupPermission(adminMask, GroupActionType.RemoveMembers));
            Assert.False(_engine.HasGroupPermission(adminMask, GroupActionType.DeleteGroup));

            Assert.True(_engine.HasGroupPermission(ownerMask, GroupActionType.DeleteGroup));
            Assert.True(_engine.HasGroupPermission(ownerMask, GroupActionType.ManageAdmins));
        }

        [Theory]
        [InlineData("15", true, 15)]
        [InlineData("0", true, 0)]
        [InlineData("-1", false, 0)]
        [InlineData(" 15 ", false, 0)]
        [InlineData("abc", false, 0)]
        [InlineData(null, false, 0)]
        public void TryParseMask_ShouldRejectMalformedValues(string? raw, bool expectedOk, long expectedValue)
        {
            var ok = _engine.TryParseMask(raw, out var parsed);
            Assert.Equal(expectedOk, ok);
            Assert.Equal(expectedValue, parsed);
        }

        [Fact]
        public void PermissionConstants_BuildAndExtractClaimType_ShouldRoundTrip()
        {
            var claimType = PermissionConstants.BuildClaimType("posts");
            Assert.Equal("perm:POSTS", claimType);

            Assert.True(PermissionConstants.TryExtractFunctionId(claimType, out var fn));
            Assert.Equal("POSTS", fn);

            Assert.False(PermissionConstants.TryExtractFunctionId("other:POSTS", out _));
        }
    }
}
