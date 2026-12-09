using BusinessLogic.Services;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace SmartLib.Tests.Services
{
    public class ReportServiceTests
    {
        [Fact]
        public async Task GetReports_WhenUserIsReader_ThrowsUnauthorizedAccessException()
        {
            var options = new DbContextOptionsBuilder<global::DataAccess.SmartLibDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            await using var context = new global::DataAccess.SmartLibDbContext(options);
            context.Users.Add(new User
            {
                UserId = 42,
                FullName = "Reader User",
                Email = "reader@smartlib.ua",
                PasswordHash = "hash",
                Role = UserRole.Reader,
                IsActive = true
            });
            await context.SaveChangesAsync();

            var service = new ReportService(context);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetPopularBooksAsync(42));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetMonthlyLoansAsync(42));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetLoansByGenreAsync(42));
        }

        [Fact]
        public async Task GetReports_WhenUserIsLibrarian_ThrowsUnauthorizedAccessException()
        {
            var options = new DbContextOptionsBuilder<global::DataAccess.SmartLibDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            await using var context = new global::DataAccess.SmartLibDbContext(options);
            context.Users.Add(new User
            {
                UserId = 43,
                FullName = "Librarian User",
                Email = "librarian@smartlib.ua",
                PasswordHash = "hash",
                Role = UserRole.Librarian,
                IsActive = true
            });
            await context.SaveChangesAsync();

            var service = new ReportService(context);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetPopularBooksAsync(43));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetMonthlyLoansAsync(43));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetLoansByGenreAsync(43));
        }
    }
}