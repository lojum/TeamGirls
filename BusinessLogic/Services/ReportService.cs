using DataAccess;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BusinessLogic.Services
{
    public interface IReportService
    {
        Task<IReadOnlyList<PopularBookReportView>> GetPopularBooksAsync(long userId, int limit = 10);
        Task<IReadOnlyList<MonthlyLoanReportView>> GetMonthlyLoansAsync(long userId);
        Task<IReadOnlyList<LoansByGenreReportView>> GetLoansByGenreAsync(long userId);
    }

    public sealed class ReportService : IReportService
    {
        private readonly SmartLibDbContext _context;
        private readonly ILogger<ReportService> _logger;

        public ReportService(SmartLibDbContext context, ILogger<ReportService>? logger = null)
        {
            _context = context;
            _logger = logger ?? NullLogger<ReportService>.Instance;
        }

        public async Task<IReadOnlyList<PopularBookReportView>> GetPopularBooksAsync(long userId, int limit = 10)
        {
            await EnsureAdminAsync(userId);

            var safeLimit = Math.Clamp(limit, 1, 100);

            try
            {
                return await _context.PopularBookReports
                    .AsNoTracking()
                    .OrderByDescending(r => r.LoansCount)
                    .ThenBy(r => r.Title)
                    .Take(safeLimit)
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load popular books report for user {UserId}", userId);
                throw;
            }
        }

        public async Task<IReadOnlyList<MonthlyLoanReportView>> GetMonthlyLoansAsync(long userId)
        {
            await EnsureAdminAsync(userId);

            try
            {
                return await _context.MonthlyLoanReports
                    .AsNoTracking()
                    .OrderBy(r => r.Month)
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load monthly loans report for user {UserId}", userId);
                throw;
            }
        }

        public async Task<IReadOnlyList<LoansByGenreReportView>> GetLoansByGenreAsync(long userId)
        {
            await EnsureAdminAsync(userId);

            try
            {
                return await _context.LoansByGenreReports
                    .AsNoTracking()
                    .OrderByDescending(r => r.LoansCount)
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load loans by genre report for user {UserId}", userId);
                throw;
            }
        }

        private async Task EnsureAdminAsync(long userId)
        {
            var isAdmin = await _context.Users
                .AsNoTracking()
                .AnyAsync(u => u.UserId == userId && u.Role == UserRole.Admin && u.IsActive);

            if (!isAdmin)
            {
                _logger.LogWarning("Unauthorized attempt to access admin reports by user {UserId}", userId);
                throw new UnauthorizedAccessException("Only an active administrator can view analytical reports.");
            }
        }
    }
}