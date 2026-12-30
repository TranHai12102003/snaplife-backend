using Microsoft.EntityFrameworkCore;
using SL.Domain.Common.Helpers;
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
                                       && r.TargetId == targetId
                                       && r.IsActive == true);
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

        public Task<List<ReactionType>> GetTopReactionTypesAsync(long postId, int take = 3)
        {
            return _context.Reactions
                .AsNoTracking()
                .Where(r => r.TargetType == ReactionTargetType.Post
                         && r.TargetId == postId
                         && r.IsActive == true)
                .GroupBy(r => r.Type)
                .OrderByDescending(g => g.Count())
                .Select(g => g.Key)
                .Take(take)
                .ToListAsync();
        }

        public async Task<List<string>> GetTopReactionEmojisAsync(long postId, int take = 3)
        {
            var rows = await _context.Reactions
                .AsNoTracking()
                .Where(r => r.TargetType == ReactionTargetType.Post
                         && r.TargetId == postId
                         && r.IsActive == true)
                .Select(r => new { r.Type, r.Emoji })
                .ToListAsync();

            return rows
                .Select(r => ReactionEmojiHelper.ResolveEmoji(r.Type, r.Emoji))
                .GroupBy(ReactionEmojiHelper.CanonicalKey)
                .OrderByDescending(g => g.Count())
                .Select(g => g.First())
                .Take(take)
                .ToList();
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
