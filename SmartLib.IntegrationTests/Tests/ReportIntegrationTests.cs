using BusinessLogic.Services;
using Microsoft.EntityFrameworkCore;
using SmartLib.IntegrationTests.Infrastructure;

namespace SmartLib.IntegrationTests.Tests
{
    [Trait("Category", "Integration")]
    public class ReportIntegrationTests : IntegrationTestBase
    {
        public ReportIntegrationTests(PostgresServer server) : base(server)
        {
        }

        [Fact]
        public async Task GetReports_ForAdminFromSeedData_ReturnsExpectedRows()
        {
            await using var context = Db.CreateContext();
            var adminId = await context.Users
                .Where(u => u.Email == "s.shelep@smartlib.ua")
                .Select(u => u.UserId)
                .SingleAsync();

            var service = new ReportService(context);

            var popular = await service.GetPopularBooksAsync(adminId);
            var monthly = await service.GetMonthlyLoansAsync(adminId);
            var byGenre = await service.GetLoansByGenreAsync(adminId);

            Assert.NotEmpty(popular);
            Assert.True(popular.Count <= 10);
            Assert.NotEmpty(monthly);
            Assert.NotEmpty(byGenre);
        }
    }
}