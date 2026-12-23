using Moq;
using SL.Domain.Entities;
using SL.Domain.Interfaces.Repositories;
using SL.Domain.Interfaces.Services;
using SL.Services.Services;
using Xunit;

namespace SL.Tests.Services
{
    public class ExpenseServiceTests
    {
        private readonly Mock<IExpenseRepository> _expenseRepoMock = new();
        private readonly Mock<IUnitOfWork> _uowMock = new();
        private readonly Mock<ICurrentUserService> _currentUserMock = new();

        private ExpenseService CreateSut() => new(
            _expenseRepoMock.Object,
            _uowMock.Object,
            _currentUserMock.Object);

        [Fact]
        public async Task DeleteCategoryAsync_WhenDefaultCategory_ReturnsError()
        {
            _currentUserMock.Setup(x => x.UserId).Returns("user-1");
            _expenseRepoMock.Setup(x => x.GetCategoryByIdAsync(1))
                .ReturnsAsync(new ExpenseCategory { Id = 1, Name = "Ăn sáng", IsDefault = true, IsActive = true });

            var sut = CreateSut();
            var result = await sut.DeleteCategoryAsync(1);

            Assert.False(result.IsSuccess);
            _uowMock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GetExpenseSummaryAsync_CalculatesTotalAverageAndBreakdownCorrectly()
        {
            const string userId = "user-1";
            var start = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc);
            var end = new DateTime(2026, 9, 10, 23, 59, 59, DateTimeKind.Utc); // 10 days

            _currentUserMock.Setup(x => x.UserId).Returns(userId);
            _expenseRepoMock.Setup(x => x.GetExpensePostsInRangeAsync(userId, start, end, false))
                .ReturnsAsync(new List<Post>
                {
                    new()
                    {
                        Id = 1, UserId = userId, IsExpense = true, Amount = 60000, Currency = "VND", FoodName = "Phở",
                        ExpenseCategoryId = 1, ExpenseCategory = new ExpenseCategory { Id = 1, Name = "Ăn sáng", Icon = "🍳", Color = "#FF9800" },
                        CreatedDate = new DateTime(2026, 9, 2, 1, 0, 0, DateTimeKind.Utc)
                    },
                    new()
                    {
                        Id = 2, UserId = userId, IsExpense = true, Amount = 40000, Currency = "VND", FoodName = "Cà phê",
                        ExpenseCategoryId = 4, ExpenseCategory = new ExpenseCategory { Id = 4, Name = "Cà phê", Icon = "☕", Color = "#795548" },
                        CreatedDate = new DateTime(2026, 9, 3, 2, 0, 0, DateTimeKind.Utc)
                    }
                });

            var sut = CreateSut();
            var summary = await sut.GetExpenseSummaryAsync(start, end);

            Assert.Equal(100000, summary.TotalAmount);
            Assert.Equal(2, summary.TotalExpenses);
            Assert.Equal(10000, summary.DailyAverage);
            Assert.Equal(2, summary.Categories.Count);
            Assert.Equal(60.0, summary.Categories[0].Percentage);
            Assert.Equal(40.0, summary.Categories[1].Percentage);
        }

        [Fact]
        public async Task GetFoodCalendarAsync_ReturnsAllSnapItemsWithinSameDay()
        {
            const string userId = "user-1";
            var start = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc);
            var end = start.AddMonths(1).AddTicks(-1);

            _currentUserMock.Setup(x => x.UserId).Returns(userId);
            _expenseRepoMock.Setup(x => x.GetExpensePostsInRangeAsync(userId, start, end, true))
                .ReturnsAsync(new List<Post>
                {
                    new()
                    {
                        Id = 10,
                        UserId = userId,
                        IsExpense = true,
                        Amount = 45000,
                        Currency = "VND",
                        FoodName = "Phở bò",
                        LocationName = "Lò Đúc, Hai Bà Trưng",
                        ExpenseCategory = new ExpenseCategory { Id = 1, Name = "Ăn sáng" },
                        CreatedDate = new DateTime(2026, 9, 5, 1, 30, 0, DateTimeKind.Utc),
                        PostMedias = new List<PostMedia>
                        {
                            new() { Id = 1, DisplayOrder = 0, File = new SysFile { Id = 1, FilePath = "/snaps/pho.jpg" } }
                        }
                    },
                    new()
                    {
                        Id = 11,
                        UserId = userId,
                        IsExpense = true,
                        Amount = 55000,
                        Currency = "VND",
                        FoodName = "Cà phê muối",
                        ExpenseCategory = new ExpenseCategory { Id = 4, Name = "Cà phê" },
                        CreatedDate = new DateTime(2026, 9, 5, 6, 0, 0, DateTimeKind.Utc),
                        PostMedias = new List<PostMedia>
                        {
                            new() { Id = 2, DisplayOrder = 0, File = new SysFile { Id = 2, FilePath = "/snaps/coffee.jpg" } }
                        }
                    },
                    new()
                    {
                        Id = 12,
                        UserId = userId,
                        IsExpense = true,
                        Amount = 30000,
                        Currency = "VND",
                        FoodName = "Bánh mì",
                        ExpenseCategory = new ExpenseCategory { Id = 3, Name = "Ăn vặt" },
                        CreatedDate = new DateTime(2026, 9, 5, 10, 0, 0, DateTimeKind.Utc),
                        PostMedias = new List<PostMedia>()
                    }
                });

            var sut = CreateSut();
            var days = await sut.GetFoodCalendarAsync(2026, 9);

            var day = Assert.Single(days);
            Assert.Equal(new DateOnly(2026, 9, 5), day.Date);
            Assert.Equal(130000, day.TotalAmount);
            Assert.Equal(3, day.Count);
            Assert.Equal("/snaps/pho.jpg", day.ThumbnailUrl);
            Assert.Equal(3, day.Items.Count);
            Assert.Equal(10, day.Items[0].PostId);
            Assert.Equal("/snaps/pho.jpg", day.Items[0].ThumbnailUrl);
            Assert.Equal(11, day.Items[1].PostId);
            Assert.Equal("/snaps/coffee.jpg", day.Items[1].ThumbnailUrl);
            Assert.Equal(12, day.Items[2].PostId);
            Assert.Null(day.Items[2].ThumbnailUrl);
            Assert.Equal("Bánh mì", day.Items[2].FoodName);
        }
    }
}
