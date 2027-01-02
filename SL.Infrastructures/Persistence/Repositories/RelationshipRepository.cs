using Microsoft.EntityFrameworkCore;
using SL.Domain.Entities;
using SL.Domain.Enums;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.VModels.User;
using SL.Infrastructures.EntityFramework;
using SL.Infrastructures.Identity;

namespace SL.Infrastructures.Persistence.Repositories
{
    public class RelationshipRepository : IRelationshipRepository
    {
        private readonly SnapLifeContext _context;

        public RelationshipRepository(SnapLifeContext context)
        {
            _context = context;
        }

        public Task<UserRelationship?> GetByIdAsync(long id)
        {
            return _context.UserRelationships.FindAsync(id).AsTask();
        }

        public Task<UserRelationship?> GetDirectRelationshipAsync(
            string sourceUserId,
            string targetUserId,
            RelationshipType type,
            RelationshipStatus? status = null)
        {
            var query = _context.UserRelationships
                .Where(r => r.SourceUserId == sourceUserId
                         && r.TargetUserId == targetUserId
                         && r.Type == type);

            if (status.HasValue)
            {
                query = query.Where(r => r.Status == status.Value);
            }

            return query.FirstOrDefaultAsync();
        }

        public Task<UserRelationship?> GetMutualRelationshipAsync(
            string userId1,
            string userId2,
            RelationshipType type,
            RelationshipStatus? status = null)
        {
            var query = _context.UserRelationships
                .Where(r => ((r.SourceUserId == userId1 && r.TargetUserId == userId2) ||
                             (r.SourceUserId == userId2 && r.TargetUserId == userId1))
                         && r.Type == type);

            if (status.HasValue)
            {
                query = query.Where(r => r.Status == status.Value);
            }

            return query.FirstOrDefaultAsync();
        }

        public Task<List<UserRelationship>> GetAllBetweenUsersAsync(string userId1, string userId2)
        {
            return _context.UserRelationships
                .Where(r => (r.SourceUserId == userId1 && r.TargetUserId == userId2) ||
                            (r.SourceUserId == userId2 && r.TargetUserId == userId1))
                .ToListAsync();
        }

        public Task<List<string>> GetFriendIdsAsync(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return Task.FromResult(new List<string>());

            return _context.UserRelationships
                .AsNoTracking()
                .Where(r => (r.SourceUserId == userId || r.TargetUserId == userId)
                         && r.Type == RelationshipType.Friend
                         && r.Status == RelationshipStatus.Accepted
                         && r.IsActive == true)
                .Select(r => r.SourceUserId == userId ? r.TargetUserId : r.SourceUserId)
                .Distinct()
                .ToListAsync();
        }

        public Task<List<string>> GetBlockedUserIdsAsync(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return Task.FromResult(new List<string>());

            return _context.UserRelationships
                .AsNoTracking()
                .Where(r => (r.SourceUserId == userId || r.TargetUserId == userId)
                         && r.Type == RelationshipType.Block
                         && r.IsActive == true)
                .Select(r => r.SourceUserId == userId ? r.TargetUserId : r.SourceUserId)
                .Distinct()
                .ToListAsync();
        }

        public async Task<HashSet<string>> GetFollowingIdsAsync(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return new HashSet<string>();

            var ids = await _context.UserRelationships
                .AsNoTracking()
                .Where(r => r.SourceUserId == userId && r.Type == RelationshipType.Follow)
                .Select(r => r.TargetUserId)
                .ToListAsync();

            return ids.ToHashSet();
        }

        public async Task<HashSet<string>> GetSentFriendRequestIdsAsync(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return new HashSet<string>();

            var ids = await _context.UserRelationships
                .AsNoTracking()
                .Where(r => r.SourceUserId == userId
                         && r.Type == RelationshipType.FriendRequest
                         && r.Status == RelationshipStatus.Pending
                         && r.IsActive == true)
                .Select(r => r.TargetUserId)
                .ToListAsync();

            return ids.ToHashSet();
        }

        public Task<bool> IsFriendAsync(string userId1, string userId2)
        {
            if (string.IsNullOrEmpty(userId1) || string.IsNullOrEmpty(userId2) || userId1 == userId2)
                return Task.FromResult(false);

            return _context.UserRelationships
                .AsNoTracking()
                .AnyAsync(r => ((r.SourceUserId == userId1 && r.TargetUserId == userId2)
                             || (r.SourceUserId == userId2 && r.TargetUserId == userId1))
                            && r.Type == RelationshipType.Friend
                            && r.Status == RelationshipStatus.Accepted
                            && r.IsActive == true);
        }

        public Task<bool> IsBlockedAsync(string userId1, string userId2)
        {
            if (string.IsNullOrEmpty(userId1) || string.IsNullOrEmpty(userId2) || userId1 == userId2)
                return Task.FromResult(false);

            return _context.UserRelationships
                .AsNoTracking()
                .AnyAsync(r => ((r.SourceUserId == userId1 && r.TargetUserId == userId2)
                             || (r.SourceUserId == userId2 && r.TargetUserId == userId1))
                            && r.Type == RelationshipType.Block
                            && r.IsActive == true);
        }

        public Task<int> CountFriendsAsync(string userId)
        {
            return _context.UserRelationships
                .AsNoTracking()
                .CountAsync(r => (r.SourceUserId == userId || r.TargetUserId == userId)
                              && r.Type == RelationshipType.Friend
                              && r.Status == RelationshipStatus.Accepted
                              && r.IsActive == true);
        }

        public Task<(long TotalRecords, List<AppUser> Users)> GetFollowersAsync(string userId, RelationshipFilterVModel filter)
        {
            var query =
                from r in _context.UserRelationships.AsNoTracking()
                join u in _context.Users.AsNoTracking() on r.SourceUserId equals u.Id
                where r.TargetUserId == userId && r.Type == RelationshipType.Follow
                select u;

            return PaginateUsersAsync(query, filter);
        }

        public Task<(long TotalRecords, List<AppUser> Users)> GetFollowingAsync(string userId, RelationshipFilterVModel filter)
        {
            var query =
                from r in _context.UserRelationships.AsNoTracking()
                join u in _context.Users.AsNoTracking() on r.TargetUserId equals u.Id
                where r.SourceUserId == userId && r.Type == RelationshipType.Follow
                select u;

            return PaginateUsersAsync(query, filter);
        }

        public Task<(long TotalRecords, List<AppUser> Users)> GetFriendsAsync(string userId, RelationshipFilterVModel filter)
        {
            var friendsFromSource =
                from r in _context.UserRelationships.AsNoTracking()
                join u in _context.Users.AsNoTracking() on r.SourceUserId equals u.Id
                where r.TargetUserId == userId && r.Type == RelationshipType.Friend && r.Status == RelationshipStatus.Accepted
                select u;

            var friendsFromTarget =
                from r in _context.UserRelationships.AsNoTracking()
                join u in _context.Users.AsNoTracking() on r.TargetUserId equals u.Id
                where r.SourceUserId == userId && r.Type == RelationshipType.Friend && r.Status == RelationshipStatus.Accepted
                select u;

            var query = friendsFromSource.Union(friendsFromTarget);
            return PaginateUsersAsync(query, filter);
        }

        public Task<(long TotalRecords, List<AppUser> Users)> GetBlockedUsersAsync(string userId, RelationshipFilterVModel filter)
        {
            var query =
                from r in _context.UserRelationships.AsNoTracking()
                join u in _context.Users.AsNoTracking() on r.TargetUserId equals u.Id
                where r.SourceUserId == userId
                   && r.Type == RelationshipType.Block
                   && r.IsActive == true
                   && u.IsActive == true
                select u;

            return PaginateUsersAsync(query, filter);
        }

        public async Task<List<PendingFriendRequestRecord>> GetPendingFriendRequestsAsync(string targetUserId)
        {
            var rows = await (
                from r in _context.UserRelationships.AsNoTracking()
                join u in _context.Users.AsNoTracking() on r.SourceUserId equals u.Id
                where r.TargetUserId == targetUserId
                   && r.Type == RelationshipType.FriendRequest
                   && r.Status == RelationshipStatus.Pending
                orderby r.CreatedDate descending
                select new
                {
                    r.Id,
                    r.SourceUserId,
                    u.UserName,
                    u.FirstName,
                    u.LastName,
                    u.AvatarUrl,
                    r.CreatedDate
                }
            ).ToListAsync();

            return rows.Select(x => new PendingFriendRequestRecord(
                x.Id,
                x.SourceUserId,
                x.UserName,
                $"{x.FirstName} {x.LastName}".Trim(),
                x.AvatarUrl,
                x.CreatedDate)).ToList();
        }

        public async Task AddAsync(UserRelationship relationship)
        {
            await _context.UserRelationships.AddAsync(relationship);
        }

        public void Remove(UserRelationship relationship)
        {
            _context.UserRelationships.Remove(relationship);
        }

        public void RemoveRange(IEnumerable<UserRelationship> relationships)
        {
            _context.UserRelationships.RemoveRange(relationships);
        }

        private static async Task<(long TotalRecords, List<AppUser> Users)> PaginateUsersAsync(
            IQueryable<AspNetUsers> query,
            RelationshipFilterVModel filter)
        {
            var total = await query.CountAsync();
            var page = Math.Max(1, filter.PageNumber);
            var size = Math.Clamp(filter.PageSize, 1, 100);

            var users = await query
                .OrderByDescending(u => u.CreatedDate)
                .Skip((page - 1) * size)
                .Take(size)
                .ToListAsync();

            return (total, users.Select(u => u.ToAppUser()).ToList());
        }
    }
}
