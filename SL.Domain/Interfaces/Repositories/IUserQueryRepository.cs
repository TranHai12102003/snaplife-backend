using SL.Domain.Entities;
using SL.Domain.VModels.User;

namespace SL.Domain.Interfaces.Repositories
{
    public interface IUserQueryRepository
    {
        Task<(long TotalRecords, List<AppUser> Users)> SearchUsersAsync(
            UserSearchFilterVModel filter,
            IReadOnlyCollection<string>? excludeUserIds = null,
            IReadOnlyCollection<string>? friendUserIds = null);
    }
}
