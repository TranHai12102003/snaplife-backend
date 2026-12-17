using SL.Domain.Entities;
using SL.Domain.Enums;

namespace SL.Domain.Interfaces.Repositories
{
    public record ReactionWithUser(Reaction Reaction, AppUser? User);

    public interface IReactionRepository
    {
        Task<Reaction?> GetUserReactionAsync(string userId, ReactionTargetType targetType, long targetId);
        Task<List<ReactionWithUser>> GetPostReactionsWithUsersAsync(long postId);
        Task AddAsync(Reaction reaction);
        void Remove(Reaction reaction);
    }
}
