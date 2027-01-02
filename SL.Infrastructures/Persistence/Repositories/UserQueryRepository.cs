using Microsoft.EntityFrameworkCore;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.VModels.User;
using SL.Infrastructures.EntityFramework;
using SL.Infrastructures.Identity;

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
            IReadOnlyCollection<string>? excludeUserIds = null,
            IReadOnlyCollection<string>? friendUserIds = null)
        {
            var query = ApplySearchFilter(
                _context.Users.AsNoTracking(),
                filter,
                excludeUserIds,
                friendUserIds);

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

        internal static IQueryable<AspNetUsers> ApplySearchFilter(
            IQueryable<AspNetUsers> source,
            UserSearchFilterVModel filter,
            IReadOnlyCollection<string>? excludeUserIds = null,
            IReadOnlyCollection<string>? friendUserIds = null)
        {
            var query = source.Where(u => u.IsActive == true);

            if (excludeUserIds != null && excludeUserIds.Count > 0)
            {
                var excludeList = excludeUserIds.ToList();
                query = query.Where(u => !excludeList.Contains(u.Id));
            }

            var friendIds = friendUserIds != null && friendUserIds.Count > 0
                ? friendUserIds.ToList()
                : new List<string>();
            var hasFriends = friendIds.Count > 0;

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var kw = filter.Keyword.Trim().ToLower();
                var exactHandle = kw.TrimStart('@').Trim();

                if (string.IsNullOrEmpty(exactHandle))
                {
                    query = hasFriends
                        ? query.Where(u => (!u.IsPrivate || friendIds.Contains(u.Id))
                                        && ((u.UserName != null && u.UserName.ToLower().Contains(kw))
                                         || (u.FirstName != null && u.FirstName.ToLower().Contains(kw))
                                         || (u.LastName != null && u.LastName.ToLower().Contains(kw))))
                        : query.Where(u => !u.IsPrivate
                                        && ((u.UserName != null && u.UserName.ToLower().Contains(kw))
                                         || (u.FirstName != null && u.FirstName.ToLower().Contains(kw))
                                         || (u.LastName != null && u.LastName.ToLower().Contains(kw))));
                }
                else if (hasFriends)
                {
                    query = query.Where(u =>
                        ((!u.IsPrivate || friendIds.Contains(u.Id))
                            && ((u.UserName != null && (u.UserName.ToLower().Contains(kw) || u.UserName.ToLower().Contains(exactHandle)))
                             || (u.FirstName != null && u.FirstName.ToLower().Contains(kw))
                             || (u.LastName != null && u.LastName.ToLower().Contains(kw))))
                        || (u.IsPrivate && u.UserName != null && u.UserName.ToLower() == exactHandle));
                }
                else
                {
                    query = query.Where(u =>
                        (!u.IsPrivate
                            && ((u.UserName != null && (u.UserName.ToLower().Contains(kw) || u.UserName.ToLower().Contains(exactHandle)))
                             || (u.FirstName != null && u.FirstName.ToLower().Contains(kw))
                             || (u.LastName != null && u.LastName.ToLower().Contains(kw))))
                        || (u.IsPrivate && u.UserName != null && u.UserName.ToLower() == exactHandle));
                }
            }
            else
            {
                query = hasFriends
                    ? query.Where(u => !u.IsPrivate || friendIds.Contains(u.Id))
                    : query.Where(u => !u.IsPrivate);
            }

            return query;
        }
    }
}
