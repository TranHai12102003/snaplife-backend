using SL.Domain.VModels.User;
using SL.Infrastructures.Identity;
using SL.Infrastructures.Persistence.Repositories;
using Xunit;

namespace SL.Tests.Persistence
{
    public class RepositoryFilterQueryTests
    {
        private static List<AspNetUsers> SampleUsers() =>
        [
            new() { Id = "u-public", UserName = "minhtran", FirstName = "Minh", LastName = "Trần", IsPrivate = false, IsActive = true },
            new() { Id = "u-private-stranger", UserName = "minhanh", FirstName = "Minh", LastName = "Anh", IsPrivate = true, IsActive = true },
            new() { Id = "u-private-friend", UserName = "minhkhoa", FirstName = "Minh", LastName = "Khoa", IsPrivate = true, IsActive = true },
            new() { Id = "u-inactive", UserName = "minhghost", FirstName = "Minh", LastName = "Ghost", IsPrivate = false, IsActive = false }
        ];

        [Fact]
        public void ApplySearchFilter_EmptyKeyword_HidesPrivateStrangers_ShowsPublicAndPrivateFriends()
        {
            var source = SampleUsers().AsQueryable();

            var result = UserQueryRepository.ApplySearchFilter(
                source,
                new UserSearchFilterVModel { Keyword = "" },
                excludeUserIds: null,
                friendUserIds: new[] { "u-private-friend" })
                .Select(u => u.Id)
                .ToList();

            Assert.Contains("u-public", result);
            Assert.Contains("u-private-friend", result);
            Assert.DoesNotContain("u-private-stranger", result);
            Assert.DoesNotContain("u-inactive", result);
        }

        [Fact]
        public void ApplySearchFilter_FuzzyKeyword_HidesPrivateStranger_UntilExactUsernameIsEntered()
        {
            var source = SampleUsers().AsQueryable();
            var friends = new[] { "u-private-friend" };

            // 1. Fuzzy search "minh" -> private stranger hidden, public + private friend shown
            var fuzzyIds = UserQueryRepository.ApplySearchFilter(
                source,
                new UserSearchFilterVModel { Keyword = "minh" },
                excludeUserIds: null,
                friendUserIds: friends)
                .Select(u => u.Id)
                .ToList();

            Assert.Contains("u-public", fuzzyIds);
            Assert.Contains("u-private-friend", fuzzyIds);
            Assert.DoesNotContain("u-private-stranger", fuzzyIds);

            // 2. Exact handle "@MinhAnh" -> private stranger found
            var exactWithAtIds = UserQueryRepository.ApplySearchFilter(
                source,
                new UserSearchFilterVModel { Keyword = "  @MinhAnh  " },
                excludeUserIds: null,
                friendUserIds: friends)
                .Select(u => u.Id)
                .ToList();

            Assert.Equal(new[] { "u-private-stranger" }, exactWithAtIds);

            // 3. Exact handle without '@' "minhanh" -> private stranger found
            var exactPlainIds = UserQueryRepository.ApplySearchFilter(
                source,
                new UserSearchFilterVModel { Keyword = "minhanh" },
                excludeUserIds: null,
                friendUserIds: Array.Empty<string>())
                .Select(u => u.Id)
                .ToList();

            Assert.Equal(new[] { "u-private-stranger" }, exactPlainIds);

            // 4. Bare "@" -> private stranger still hidden
            var bareAtIds = UserQueryRepository.ApplySearchFilter(
                source,
                new UserSearchFilterVModel { Keyword = "@" },
                excludeUserIds: null,
                friendUserIds: Array.Empty<string>())
                .Select(u => u.Id)
                .ToList();

            Assert.DoesNotContain("u-private-stranger", bareAtIds);
        }
    }
}
