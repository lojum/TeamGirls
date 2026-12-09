using BusinessLogic.Services;
using Domain.Entities;
using Presentation.Services;
using Domain.Enums;

namespace SmartLib.Tests.Helpers
{
    // Fake LoanService: запам'ятовує виклик і за потреби кидає заданий виняток
    public sealed class FakeLoanService : ILoanService
    {
        public event BookLoanedEventHandler? BookLoaned;
        public event BookReturnedEventHandler? BookReturned;

        public Exception? ExceptionToThrow { get; set; }
        public (string InventoryNumber, long LibrarianId)? LastReturn { get; private set; }
        public List<ReaderLoanSummary> ActiveLoans { get; } = new();
        public (string InventoryNumber, string ReaderEmail, long LibrarianId, int LoanDays)? LastIssue { get; private set; }

        public Task<Loan> IssueBookAsync(string inventoryNumber, string readerEmail, long librarianId,
            int loanDays = LoanService.LoanPeriodDays)
        {
            LastIssue = (inventoryNumber, readerEmail, librarianId, loanDays);
            if (ExceptionToThrow is not null)
                throw ExceptionToThrow;

            var dueDate = new DateTime(2026, 11, 11).AddDays(loanDays - LoanService.LoanPeriodDays);
            BookLoaned?.Invoke(this, new LoanEventArgs { BookTitle = "Кобзар", ReaderName = "Олена Бондаренко", DueDate = dueDate });
            return Task.FromResult(new Loan { DueDate = dueDate });
        }

        public Task<Loan> ReturnBookAsync(string inventoryNumber, long librarianId)
        {
            LastReturn = (inventoryNumber, librarianId);
            if (ExceptionToThrow is not null)
                throw ExceptionToThrow;

            BookReturned?.Invoke(this, new ReturnEventArgs
            {
                BookTitle = "1984",
                ReaderName = "Іван Ковальчук",
                ReturnedAt = new DateTime(2026, 10, 28),
                DaysOverdue = DaysOverdueOnReturn
            });
            return Task.FromResult(new Loan { ReturnedAt = new DateTime(2026, 10, 28) });
        }

        public int DaysOverdueOnReturn { get; set; }

        public Task<IReadOnlyList<ReaderLoanSummary>> GetActiveLoansAsync(long readerId) =>
            Task.FromResult<IReadOnlyList<ReaderLoanSummary>>(ActiveLoans);
    }

    // Stub панелі бібліотекаря: повертає заздалегідь підготовлені дані
    public sealed class FakeLibrarianDashboardService : ILibrarianDashboardService
    {
        public List<CopySummary> Copies { get; set; } = new();
        public List<ReaderOption> Readers { get; set; } = new();
        public List<LoanActivity> Activity { get; set; } = new();
        public bool ThrowOnLoad { get; set; }
        public int LoadCount { get; private set; }

        public Task<IReadOnlyList<CopySummary>> GetCopiesAsync()
        {
            LoadCount++;
            if (ThrowOnLoad)
                throw new InvalidOperationException("Database is unavailable");
            return Task.FromResult<IReadOnlyList<CopySummary>>(Copies);
        }

        public Task<IReadOnlyList<ReaderOption>> GetActiveReadersAsync() =>
            Task.FromResult<IReadOnlyList<ReaderOption>>(Readers);

        public Task<IReadOnlyList<LoanActivity>> GetRecentActivityAsync(int count = LibrarianDashboardService.RecentActivityCount) =>
            Task.FromResult<IReadOnlyList<LoanActivity>>(Activity.Take(count).ToList());
    }

    public sealed class FakeNavigationService : IWindowNavigationService
    {
        public bool MainShown { get; private set; }
        public string? LastAdminName { get; private set; }
        public long? LastAdminId { get; private set; }
        public (string Name, long Id)? LastLibrarian { get; private set; }
        public (string Name, long Id)? LastReader { get; private set; }

        public void ShowMain() => MainShown = true;
        public void ShowLogin() { }
        public void ShowRegistration() { }
        public void ShowAdminDashboard(string adminName, long adminId)
        {
            LastAdminName = adminName;
            LastAdminId = adminId;
        }
        public void ShowLibrarianDashboard(string librarianName, long librarianId) =>
            LastLibrarian = (librarianName, librarianId);
        public void ShowReaderDashboard(string readerName, long readerId) =>
            LastReader = (readerName, readerId);
    }

    public sealed class FakeAuthService : IAuthService
    {
        public User? UserToReturn { get; set; }
        public Exception? ExceptionToThrow { get; set; }
        public int AuthenticateCallCount { get; private set; }
        public (string Email, string Password)? LastCredentials { get; private set; }

        public Task<User?> AuthenticateAsync(string email, string password)
        {
            AuthenticateCallCount++;
            LastCredentials = (email, password);

            if (ExceptionToThrow is not null)
                throw ExceptionToThrow;

            return Task.FromResult(UserToReturn);
        }
    }

    // Fake сервісу фонду: запам'ятовує виклики і за потреби кидає заданий виняток
    public sealed class FakeBookManagementService : IBookManagementService
    {
        public Exception? ExceptionToThrow { get; set; }
        public (NewBookRequest Request, long UserId)? LastAdd { get; private set; }
        public (string InventoryNumber, string? Reason, long UserId)? LastWriteOff { get; private set; }

        public Task<BookCopy> AddBookAsync(NewBookRequest request, long userId)
        {
            LastAdd = (request, userId);
            if (ExceptionToThrow is not null)
                throw ExceptionToThrow;
            return Task.FromResult(new BookCopy { InventoryNumber = request.InventoryNumber });
        }

        public Task<BookCopy> WriteOffCopyAsync(string inventoryNumber, string? reason, long userId)
        {
            LastWriteOff = (inventoryNumber, reason, userId);
            if (ExceptionToThrow is not null)
                throw ExceptionToThrow;
            return Task.FromResult(new BookCopy { InventoryNumber = inventoryNumber });
        }
    }

    // Замість модального вікна «New Book»: повертає заданий результат і рахує відкриття
    public sealed class FakeBookDialogService : IBookDialogService
    {
        public bool Result { get; set; }
        public long? LastUserId { get; private set; }

        public bool ShowNewBookDialog(long userId)
        {
            LastUserId = userId;
            return Result;
        }
    }
}
