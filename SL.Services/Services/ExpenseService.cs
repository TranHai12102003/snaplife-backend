using SL.Domain.Common.Constants;
using SL.Domain.Common.Models;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Domain.IServices;
using SL.Domain.VModels.Expense;
using SL.Services.Mappings;

namespace SL.Services.Services
{
    public class ExpenseService : IExpenseService
    {
        private readonly IExpenseRepository _expenseRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public ExpenseService(
            IExpenseRepository expenseRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _expenseRepository = expenseRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<ResponseResult> GetCategoriesAsync()
        {
            var currentUserId = _currentUser.UserId;
            var categories = await _expenseRepository.GetAvailableCategoriesAsync(currentUserId);

            var vmodels = categories
                .Select(c => ExpenseMappings.CategoryEntityToVModel(c, currentUserId))
                .ToList();

            return new SuccessResponseResult(vmodels);
        }

        public async Task<ResponseResult> CreateCategoryAsync(ExpenseCategoryCreateRequest request)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated);
            }

            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return new ErrorResponseResult("Tên danh mục không được để trống.");
            }

            var trimmedName = request.Name.Trim();
            if (await _expenseRepository.CategoryExistsAsync(currentUserId, trimmedName))
            {
                return new ErrorResponseResult("Danh mục này đã tồn tại.");
            }

            var category = new ExpenseCategory
            {
                Name = trimmedName,
                Icon = string.IsNullOrWhiteSpace(request.Icon) ? "🍴" : request.Icon.Trim(),
                Color = string.IsNullOrWhiteSpace(request.Color) ? "#607D8B" : request.Color.Trim(),
                IsDefault = false,
                UserId = currentUserId,
                DisplayOrder = 100,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUserId,
                IsActive = true
            };

            await _expenseRepository.AddCategoryAsync(category);
            await _unitOfWork.SaveChangesAsync();

            var vmodel = ExpenseMappings.CategoryEntityToVModel(category, currentUserId);
            return new SuccessResponseResult(vmodel, "Tạo danh mục chi tiêu thành công.");
        }

        public async Task<ResponseResult> DeleteCategoryAsync(long categoryId)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ErrorResponseResult(Strings.Messages.UserNotAuthenticated);
            }

            var category = await _expenseRepository.GetCategoryByIdAsync(categoryId);
            if (category == null || category.IsActive != true)
            {
                return new ErrorResponseResult("Danh mục không tồn tại.");
            }

            if (category.IsDefault)
            {
                return new ErrorResponseResult("Không thể xóa danh mục mặc định của hệ thống.");
            }

            if (category.UserId != currentUserId)
            {
                return new ErrorResponseResult("Bạn không có quyền xóa danh mục này.");
            }

            category.IsActive = false;
            category.UpdatedDate = DateTime.UtcNow;
            category.UpdatedBy = currentUserId;

            await _unitOfWork.SaveChangesAsync();
            return new SuccessResponseResult("Xóa danh mục chi tiêu thành công.");
        }

        public async Task<PaginationModel<ExpenseItemVModel>> GetExpenseHistoryAsync(ExpenseFilterParams filter)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new PaginationModel<ExpenseItemVModel> { TotalRecords = 0, Records = new List<ExpenseItemVModel>() };
            }

            var (totalRecords, posts) = await _expenseRepository.GetExpenseHistoryAsync(currentUserId, filter);
            var records = posts.Select(ExpenseMappings.PostToExpenseItemVModel).ToList();

            return new PaginationModel<ExpenseItemVModel>
            {
                TotalRecords = totalRecords,
                Records = records
            };
        }

        public async Task<ExpenseSummaryVModel> GetExpenseSummaryAsync(DateTime? fromDate, DateTime? toDate)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new ExpenseSummaryVModel();
            }

            var start = fromDate ?? DateTime.UtcNow.Date.AddDays(-30);
            var end = toDate ?? DateTime.UtcNow;

            var posts = await _expenseRepository.GetExpensePostsInRangeAsync(currentUserId, start, end, ascending: false);

            var totalAmount = posts.Sum(p => p.Amount ?? 0);
            var totalExpenses = posts.Count;

            var daysCount = Math.Max(1, (int)(end.Date - start.Date).TotalDays + 1);
            var dailyAverage = totalExpenses > 0 ? Math.Round(totalAmount / daysCount, 2) : 0;

            var categoryGroups = posts
                .GroupBy(p => new
                {
                    CategoryId = p.ExpenseCategoryId,
                    Name = p.ExpenseCategory != null ? p.ExpenseCategory.Name : "Khác",
                    Icon = p.ExpenseCategory != null ? p.ExpenseCategory.Icon : "🍴",
                    Color = p.ExpenseCategory != null ? p.ExpenseCategory.Color : "#9E9E9E"
                })
                .Select(g =>
                {
                    var catTotal = g.Sum(p => p.Amount ?? 0);
                    return new ExpenseCategoryBreakdownVModel
                    {
                        CategoryId = g.Key.CategoryId,
                        CategoryName = g.Key.Name,
                        Icon = g.Key.Icon,
                        Color = g.Key.Color,
                        TotalAmount = catTotal,
                        Percentage = totalAmount > 0 ? Math.Round((double)(catTotal / totalAmount) * 100, 2) : 0,
                        ExpenseCount = g.Count()
                    };
                })
                .OrderByDescending(c => c.TotalAmount)
                .ToList();

            var recentExpenses = posts.Take(5).Select(ExpenseMappings.PostToExpenseItemVModel).ToList();

            return new ExpenseSummaryVModel
            {
                Period = $"{start:dd/MM/yyyy} - {end:dd/MM/yyyy}",
                TotalAmount = totalAmount,
                Currency = "VND",
                TotalExpenses = totalExpenses,
                DailyAverage = dailyAverage,
                Categories = categoryGroups,
                RecentExpenses = recentExpenses
            };
        }

        public async Task<List<FoodCalendarDayVModel>> GetFoodCalendarAsync(int year, int month)
        {
            var currentUserId = _currentUser.UserId;
            if (string.IsNullOrEmpty(currentUserId))
            {
                return new List<FoodCalendarDayVModel>();
            }

            var startOfMonth = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
            var endOfMonth = startOfMonth.AddMonths(1).AddTicks(-1);

            var posts = await _expenseRepository.GetExpensePostsInRangeAsync(currentUserId, startOfMonth, endOfMonth, ascending: true);

            return posts
                .Where(p => p.CreatedDate.HasValue)
                .GroupBy(p => DateOnly.FromDateTime(p.CreatedDate!.Value))
                .Select(g =>
                {
                    var firstPostWithMedia = g.FirstOrDefault(p => p.PostMedias.Any(pm => pm.File != null));
                    var thumbUrl = firstPostWithMedia?.PostMedias.FirstOrDefault()?.File?.FilePath;

                    var foodNames = g
                        .Where(p => !string.IsNullOrEmpty(p.FoodName))
                        .Select(p => p.FoodName!)
                        .Distinct()
                        .ToList();

                    var items = g
                        .OrderBy(p => p.CreatedDate)
                        .Select(p => new FoodCalendarSnapItemVModel
                        {
                            PostId = p.Id,
                            ThumbnailUrl = p.PostMedias
                                .Where(pm => pm.File != null && !string.IsNullOrEmpty(pm.File.FilePath))
                                .OrderBy(pm => pm.DisplayOrder)
                                .Select(pm => pm.File!.FilePath)
                                .FirstOrDefault(),
                            FoodName = p.FoodName,
                            CategoryName = p.ExpenseCategory?.Name,
                            Amount = p.Amount ?? 0,
                            Currency = string.IsNullOrWhiteSpace(p.Currency) ? "VND" : p.Currency,
                            LocationName = p.LocationName,
                            CreatedDate = p.CreatedDate!.Value
                        })
                        .ToList();

                    return new FoodCalendarDayVModel
                    {
                        Date = g.Key,
                        TotalAmount = g.Sum(p => p.Amount ?? 0),
                        Currency = "VND",
                        Count = g.Count(),
                        ThumbnailUrl = thumbUrl,
                        FoodNames = foodNames,
                        Items = items
                    };
                })
                .OrderBy(d => d.Date)
                .ToList();
        }
    }
}
