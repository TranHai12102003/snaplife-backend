using Microsoft.EntityFrameworkCore;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Infrastructures.EntityFramework;

namespace SL.Infrastructures.Persistence.Repositories
{
    public sealed class FunctionRepository : IFunctionRepository
    {
        private readonly SnapLifeContext _context;

        public FunctionRepository(SnapLifeContext context)
        {
            _context = context;
        }

        public Task<List<AppFunction>> GetAllAsync(bool activeOnly = false, CancellationToken ct = default)
        {
            IQueryable<AppFunction> query = _context.Functions
                .AsNoTracking()
                .Include(f => f.ActionInFunctions)
                    .ThenInclude(aif => aif.Action);

            if (activeOnly)
            {
                query = query.Where(f => f.IsActive);
            }

            return query
                .OrderBy(f => f.SortOrder)
                .ThenBy(f => f.Id)
                .ToListAsync(ct);
        }

        public Task<AppFunction?> GetByIdAsync(string functionId, bool includeActions = false, CancellationToken ct = default)
        {
            var normalizedId = functionId.Trim().ToUpperInvariant();
            IQueryable<AppFunction> query = _context.Functions;

            if (includeActions)
            {
                query = query
                    .Include(f => f.ActionInFunctions)
                        .ThenInclude(aif => aif.Action);
            }

            return query.FirstOrDefaultAsync(f => f.Id == normalizedId, ct);
        }

        public Task<bool> ExistsAsync(string functionId, CancellationToken ct = default)
        {
            var normalizedId = functionId.Trim().ToUpperInvariant();
            return _context.Functions.AnyAsync(f => f.Id == normalizedId, ct);
        }

        public Task<bool> HasChildrenAsync(string functionId, CancellationToken ct = default)
        {
            var normalizedId = functionId.Trim().ToUpperInvariant();
            return _context.Functions.AnyAsync(f => f.ParentId == normalizedId, ct);
        }

        public async Task AddAsync(AppFunction function, CancellationToken ct = default)
        {
            await _context.Functions.AddAsync(function, ct);
        }

        public void Remove(AppFunction function)
        {
            _context.Functions.Remove(function);
        }

        public async Task<Dictionary<string, long>> GetSupportedMaskMapAsync(bool activeOnly = true, CancellationToken ct = default)
        {
            IQueryable<AppFunction> query = _context.Functions
                .AsNoTracking()
                .Include(f => f.ActionInFunctions)
                    .ThenInclude(aif => aif.Action);

            if (activeOnly)
            {
                query = query.Where(f => f.IsActive);
            }

            var functions = await query.ToListAsync(ct);
            var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

            foreach (var fn in functions)
            {
                long supportedMask = 0;
                foreach (var aif in fn.ActionInFunctions)
                {
                    if (aif.Action != null && aif.Action.IsActive)
                    {
                        supportedMask |= aif.ActionId;
                    }
                }
                map[fn.Id] = supportedMask;
            }

            return map;
        }

        public async Task ReplaceFunctionActionsAsync(string functionId, IEnumerable<long> actionIds, CancellationToken ct = default)
        {
            var normalizedId = functionId.Trim().ToUpperInvariant();
            var existing = await _context.ActionInFunctions
                .Where(aif => aif.FunctionId == normalizedId)
                .ToListAsync(ct);

            if (existing.Count > 0)
            {
                _context.ActionInFunctions.RemoveRange(existing);
            }

            var distinctIds = actionIds.Distinct().ToList();
            if (distinctIds.Count > 0)
            {
                var next = distinctIds.Select(aid => new ActionInFunction
                {
                    FunctionId = normalizedId,
                    ActionId = aid
                });
                await _context.ActionInFunctions.AddRangeAsync(next, ct);
            }
        }
    }
}
