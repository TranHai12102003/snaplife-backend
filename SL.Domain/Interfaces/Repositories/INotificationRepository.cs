using SL.Domain.Entities;

namespace SL.Domain.Interfaces.Repositories
{
    public interface INotificationRepository
    {
        Task AddAsync(Notification notification);
    }
}
