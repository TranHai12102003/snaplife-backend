using SL.Domain.Entities;
using SL.Domain.VModels.Expense;

namespace SL.Domain.Interfaces.Repositories
{
    public interface IExpenseRepository
    {
        Task<List<ExpenseCategory>> GetAvailableCategoriesAsync(string? currentUserId);
        Task<bool> CategoryExistsAsync(string? currentUserId, string trimmedName);
        Task<ExpenseCategory?> GetCategoryByIdAsync(long categoryId);
        Task AddCategoryAsync(ExpenseCategory category);
        Task<(long TotalRecords, List<Post> Posts)> GetExpenseHistoryAsync(string currentUserId, ExpenseFilterParams filter);
        Task<List<Post>> GetExpensePostsInRangeAsync(string currentUserId, DateTime startUtc, DateTime endUtc, bool ascending = false);
    }
}
