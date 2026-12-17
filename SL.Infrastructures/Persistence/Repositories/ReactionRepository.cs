using Microsoft.EntityFrameworkCore;
using SL.Domain.Entities;
using SL.Domain.Enums;
using SL.Domain.Interfaces.Repositories;
using SL.Infrastructures.EntityFramework;

namespace SL.Infrastructures.Persistence.Repositories
{
    public class ReactionRepository : IReactionRepository
    {
        private readonly SnapLifeContext _context;

        public ReactionRepository(SnapLifeContext context)
        {
            _context = context;
        }

        public Task<Reaction?> GetUserReactionAsync(string userId, ReactionTargetType targetType, long targetId)
        {
            return _context.Reactions
                .FirstOrDefaultAsync(r => r.UserId == userId
                                       && r.TargetType == targetType
                                       && r.TargetId == targetId);
        }

        public async Task<List<ReactionWithUser>> GetPostReactionsWithUsersAsync(long postId)
        {
            var rows = await (
                from r in _context.Reactions.AsNoTracking()
                join u in _context.Users.AsNoTracking() on r.UserId equals u.Id into userJoin
                from user in userJoin.DefaultIfEmpty()
                where r.TargetType == ReactionTargetType.Post
                   && r.TargetId == postId
                   && r.IsActive == true
                orderby r.CreatedDate descending
                select new { Reaction = r, User = user }
            ).ToListAsync();

            return rows.Select(x => new ReactionWithUser(x.Reaction, x.User?.ToAppUser())).ToList();
        }

        public async Task AddAsync(Reaction reaction)
        {
            await _context.Reactions.AddAsync(reaction);
        }

        public void Remove(Reaction reaction)
        {
            _context.Reactions.Remove(reaction);
        }
    }
}
