using Microsoft.EntityFrameworkCore;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Infrastructures.EntityFramework;

namespace SL.Infrastructures.Persistence.Repositories
{
    public class FileRepository : IFileRepository
    {
        private readonly SnapLifeContext _context;

        public FileRepository(SnapLifeContext context)
        {
            _context = context;
        }

        public Task<SysFile?> GetByIdAsync(long fileId)
        {
            return _context.SysFiles.FindAsync(fileId).AsTask();
        }

        public Task<List<SysFile>> GetActiveByIdsAsync(IEnumerable<long> fileIds)
        {
            var ids = fileIds.ToList();
            return _context.SysFiles
                .Where(f => ids.Contains(f.Id) && f.IsActive == true)
                .ToListAsync();
        }

        public async Task AddAsync(SysFile file)
        {
            await _context.SysFiles.AddAsync(file);
        }

        public void Remove(SysFile file)
        {
            _context.SysFiles.Remove(file);
        }
    }
}
