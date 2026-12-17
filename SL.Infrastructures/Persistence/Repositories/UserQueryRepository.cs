using Microsoft.EntityFrameworkCore;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.VModels.User;
using SL.Infrastructures.EntityFramework;

namespace SL.Infrastructures.Persistence.Repositories
{
    public class UserQueryRepository : IUserQueryRepository
    {
        private readonly SnapLifeContext _context;

        public UserQueryRepository(SnapLifeContext context)
        {
            _context = context;
        }

        public async Task<(long TotalRecords, List<AppUser> Users)> SearchUsersAsync(
            UserSearchFilterVModel filter,
            IReadOnlyCollection<string>? excludeUserIds = null)
        {
            var query = _context.Users.AsNoTracking().Where(u => u.IsActive == true);

            if (excludeUserIds != null && excludeUserIds.Count > 0)
            {
                query = query.Where(u => !excludeUserIds.Contains(u.Id));
            }

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var kw = filter.Keyword.Trim().ToLower();
                query = query.Where(u => (u.UserName != null && u.UserName.ToLower().Contains(kw))
                                      || (u.FirstName != null && u.FirstName.ToLower().Contains(kw))
                                      || (u.LastName != null && u.LastName.ToLower().Contains(kw)));
            }

            var total = await query.CountAsync();
            var pageNumber = Math.Max(1, filter.PageNumber);
            var pageSize = Math.Clamp(filter.PageSize, 1, 100);

            var users = await query
                .OrderByDescending(u => u.FollowersCount)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (total, users.Select(u => u.ToAppUser()).ToList());
        }
    }
}
