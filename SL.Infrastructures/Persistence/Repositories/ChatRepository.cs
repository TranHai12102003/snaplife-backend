using Microsoft.EntityFrameworkCore;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Infrastructures.EntityFramework;

namespace SL.Infrastructures.Persistence.Repositories
{
    public class ChatRepository : IChatRepository
    {
        private readonly SnapLifeContext _context;

        public ChatRepository(SnapLifeContext context)
        {
            _context = context;
        }

        public Task<Conversation?> GetConversationByIdAsync(long conversationId, bool includeParticipants = true)
        {
            IQueryable<Conversation> query = _context.Conversations;
            if (includeParticipants)
            {
                query = query.Include(c => c.Participants.Where(p => p.IsActive == true));
            }

            return query.FirstOrDefaultAsync(c => c.Id == conversationId && c.IsActive == true);
        }

        public Task<Conversation?> GetDirectConversationByKeyAsync(string directKey, bool includeParticipants = true)
        {
            IQueryable<Conversation> query = _context.Conversations;
            if (includeParticipants)
            {
                query = query.Include(c => c.Participants.Where(p => p.IsActive == true));
            }

            return query.FirstOrDefaultAsync(c => c.DirectKey == directKey && c.IsActive == true);
        }

        public Task<List<Conversation>> GetUserConversationsAsync(string userId, int pageNumber, int pageSize)
        {
            return _context.Conversations
                .AsNoTracking()
                .Where(c => c.IsActive == true &&
                            c.Participants.Any(p => p.UserId == userId && p.IsActive == true))
                .Include(c => c.Participants.Where(p => p.IsActive == true))
                .OrderByDescending(c => c.LastMessageAt ?? c.CreatedDate)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
        }

        public Task<long> CountUserConversationsAsync(string userId)
        {
            return _context.Conversations
                .AsNoTracking()
                .Where(c => c.IsActive == true &&
                            c.Participants.Any(p => p.UserId == userId && p.IsActive == true))
                .LongCountAsync();
        }

        public async Task<Dictionary<long, int>> GetUnreadCountsForUserAsync(
            string userId,
            IReadOnlyCollection<long> conversationIds)
        {
            if (conversationIds.Count == 0)
            {
                return new Dictionary<long, int>();
            }

            var grouped = await (
                from m in _context.Messages.AsNoTracking()
                join p in _context.ConversationParticipants.AsNoTracking()
                    on m.ConversationId equals p.ConversationId
                where p.UserId == userId
                      && p.IsActive == true
                      && conversationIds.Contains(m.ConversationId)
                      && m.IsActive == true
                      && !m.IsRecalled
                      && m.SenderId != userId
                      && (p.LastReadMessageId == null || m.Id > p.LastReadMessageId)
                group m by m.ConversationId into g
                select new { ConversationId = g.Key, Count = g.Count() }
            ).ToListAsync();

            return grouped.ToDictionary(x => x.ConversationId, x => x.Count);
        }

        public Task<int> GetTotalUnreadCountForUserAsync(
            string userId,
            IReadOnlyCollection<string>? blockedUserIds = null)
        {
            var hasBlocked = blockedUserIds != null && blockedUserIds.Count > 0;
            var blockedList = blockedUserIds ?? Array.Empty<string>();

            return (
                from m in _context.Messages.AsNoTracking()
                join p in _context.ConversationParticipants.AsNoTracking()
                    on m.ConversationId equals p.ConversationId
                join c in _context.Conversations.AsNoTracking()
                    on m.ConversationId equals c.Id
                where p.UserId == userId
                      && p.IsActive == true
                      && c.IsActive == true
                      && m.IsActive == true
                      && !m.IsRecalled
                      && m.SenderId != userId
                      && (!hasBlocked || !blockedList.Contains(m.SenderId))
                      && (p.LastReadMessageId == null || m.Id > p.LastReadMessageId)
                select m.Id
            ).CountAsync();
        }

        public async Task AddConversationAsync(Conversation conversation)
        {
            await _context.Conversations.AddAsync(conversation);
        }

        public Task<ConversationParticipant?> GetParticipantAsync(long conversationId, string userId)
        {
            return _context.ConversationParticipants
                .FirstOrDefaultAsync(p => p.ConversationId == conversationId && p.UserId == userId && p.IsActive == true);
        }

        public Task<Message?> GetMessageByIdAsync(long messageId)
        {
            return _context.Messages
                .Include(m => m.Conversation)
                    .ThenInclude(c => c.Participants.Where(p => p.IsActive == true))
                .FirstOrDefaultAsync(m => m.Id == messageId && m.IsActive == true);
        }

        public Task<List<Message>> GetConversationMessagesAsync(long conversationId, long? beforeMessageId, int takeCount)
        {
            var query = _context.Messages
                .AsNoTracking()
                .Where(m => m.ConversationId == conversationId && m.IsActive == true);

            if (beforeMessageId.HasValue && beforeMessageId.Value > 0)
            {
                query = query.Where(m => m.Id < beforeMessageId.Value);
            }

            return query
                .Include(m => m.File)
                .Include(m => m.RepliedPost)
                    .ThenInclude(p => p!.ExpenseCategory)
                .Include(m => m.RepliedPost)
                    .ThenInclude(p => p!.PostMedias.Where(pm => pm.IsActive == true).OrderBy(pm => pm.DisplayOrder))
                        .ThenInclude(pm => pm.File)
                .OrderByDescending(m => m.Id)
                .Take(takeCount)
                .ToListAsync();
        }

        public async Task AddMessageAsync(Message message)
        {
            await _context.Messages.AddAsync(message);
        }
    }
}
