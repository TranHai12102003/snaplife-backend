using SL.Domain.Entities;

namespace SL.Domain.Interfaces.Repositories
{
    public interface IFileRepository
    {
        Task<SysFile?> GetByIdAsync(long fileId);
        Task<List<SysFile>> GetActiveByIdsAsync(IEnumerable<long> fileIds);
        Task AddAsync(SysFile file);
        void Remove(SysFile file);
    }
}
