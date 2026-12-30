using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.VModels.Expense;
using SL.Infrastructures.EntityFramework;

namespace SL.Infrastructures.Persistence.Repositories
{
    public class ExpenseRepository : IExpenseRepository
    {
        private readonly SnapLifeContext _context;

        public ExpenseRepository(SnapLifeContext context)
        {
            _context = context;
        }

        public Task<List<ExpenseCategory>> GetAvailableCategoriesAsync(string? currentUserId)
        {
            return _context.ExpenseCategories
                .AsNoTracking()
                .Where(c => c.IsActive == true && (c.IsDefault || c.UserId == currentUserId))
                .OrderBy(c => c.DisplayOrder)
                .ThenBy(c => c.Name)
                .ToListAsync();
        }

        public Task<bool> CategoryExistsAsync(string? currentUserId, string trimmedName)
        {
            var lowerName = trimmedName.ToLower();
            return _context.ExpenseCategories
                .AnyAsync(c => c.IsActive == true
                            && (c.IsDefault || c.UserId == currentUserId)
                            && c.Name.ToLower() == lowerName);
        }

        public Task<ExpenseCategory?> GetCategoryByIdAsync(long categoryId)
        {
            return _context.ExpenseCategories.FindAsync(categoryId).AsTask();
        }

        public async Task AddCategoryAsync(ExpenseCategory category)
        {
            await _context.ExpenseCategories.AddAsync(category);
        }

        public async Task<(long TotalRecords, List<Post> Posts)> GetExpenseHistoryAsync(string currentUserId, ExpenseFilterParams filter)
        {
            var pageNumber = Math.Max(1, filter.PageNumber);
            var pageSize = Math.Clamp(filter.PageSize, 1, 100);

            var baseQuery = _context.Posts
                .AsNoTracking()
                .Where(p => p.UserId == currentUserId && p.IsExpense == true)
                .Where(BuildQueryable(filter));

            var totalRecords = await baseQuery.CountAsync();

            var posts = await baseQuery
                .Include(p => p.ExpenseCategory)
                .Include(p => p.PostMedias.Where(pm => pm.IsActive == true).OrderBy(pm => pm.DisplayOrder))
                    .ThenInclude(pm => pm.File)
                .OrderByDescending(p => p.CreatedDate)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (totalRecords, posts);
        }

        public Task<List<Post>> GetExpensePostsInRangeAsync(string currentUserId, DateTime startUtc, DateTime endUtc, bool ascending = false)
        {
            var query = _context.Posts
                .AsNoTracking()
                .Include(p => p.ExpenseCategory)
                .Include(p => p.PostMedias.Where(pm => pm.IsActive == true).OrderBy(pm => pm.DisplayOrder))
                    .ThenInclude(pm => pm.File)
                .Where(p => p.UserId == currentUserId
                         && p.IsExpense == true
                         && p.IsActive == true
                         && p.CreatedDate >= startUtc
                         && p.CreatedDate <= endUtc);

            query = ascending
                ? query.OrderBy(p => p.CreatedDate)
                : query.OrderByDescending(p => p.CreatedDate);

            return query.ToListAsync();
        }

        private static Expression<Func<Post, bool>> BuildQueryable(ExpenseFilterParams fParams)
        {
            return p =>
                p.IsActive == true &&
                (!fParams.CategoryId.HasValue || p.ExpenseCategoryId == fParams.CategoryId.Value) &&
                (!fParams.MinAmount.HasValue || p.Amount >= fParams.MinAmount.Value) &&
                (!fParams.MaxAmount.HasValue || p.Amount <= fParams.MaxAmount.Value) &&
                (string.IsNullOrEmpty(fParams.SearchString) ||
                    (p.FoodName != null && p.FoodName.Contains(fParams.SearchString)) ||
                    (p.Content != null && p.Content.Contains(fParams.SearchString))) &&
                (!fParams.FromDate.HasValue || p.CreatedDate >= fParams.FromDate.Value) &&
                (!fParams.ToDate.HasValue || p.CreatedDate <= fParams.ToDate.Value);
        }
    }
}
