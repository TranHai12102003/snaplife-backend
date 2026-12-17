using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Infrastructures.EntityFramework;

namespace SL.Infrastructures.Persistence.Repositories
{
    public class NotificationRepository : INotificationRepository
    {
        private readonly SnapLifeContext _context;

        public NotificationRepository(SnapLifeContext context)
        {
            _context = context;
        }

        public async Task AddAsync(Notification notification)
        {
            await _context.Notifications.AddAsync(notification);
        }
    }
}
