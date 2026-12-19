using Microsoft.EntityFrameworkCore;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Infrastructures.EntityFramework;

namespace SL.Infrastructures.Persistence.Repositories
{
    public sealed class ActionRepository : IActionRepository
    {
        private readonly SnapLifeContext _context;

        public ActionRepository(SnapLifeContext context)
        {
            _context = context;
        }

        public Task<List<AppAction>> GetAllAsync(bool activeOnly = false, CancellationToken ct = default)
        {
            IQueryable<AppAction> query = _context.Actions.AsNoTracking();
            if (activeOnly)
            {
                query = query.Where(a => a.IsActive);
            }

            return query
                .OrderBy(a => a.SortOrder)
                .ThenBy(a => a.Id)
                .ToListAsync(ct);
        }

        public Task<AppAction?> GetByIdAsync(long actionId, CancellationToken ct = default)
        {
            return _context.Actions.FirstOrDefaultAsync(a => a.Id == actionId, ct);
        }

        public Task<bool> ExistsAsync(long actionId, CancellationToken ct = default)
        {
            return _context.Actions.AnyAsync(a => a.Id == actionId, ct);
        }

        public Task<bool> IsInUseAsync(long actionId, CancellationToken ct = default)
        {
            return _context.ActionInFunctions.AnyAsync(aif => aif.ActionId == actionId, ct);
        }

        public async Task AddAsync(AppAction action, CancellationToken ct = default)
        {
            await _context.Actions.AddAsync(action, ct);
        }

        public void Remove(AppAction action)
        {
            _context.Actions.Remove(action);
        }
    }
}
