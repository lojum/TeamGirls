using BusinessLogic.Services;
using DataAccess;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using SmartLib.Tests.Helpers;
using SmartLib.Tests.TestData;
using static SmartLib.Tests.TestData.BookManagementTestData;

namespace SmartLib.Tests.Services
{
    [Trait("Category", "Unit")]
    public class BookManagementServiceTests
    {
        // Користувач із заданою роллю, наявна книга з примірником ExistingInventoryNumber у заданому статусі
        private static (SmartLibDbContext Db, BookManagementService Service, BookCopy ExistingCopy) Arrange(
            UserRole role = UserRole.Admin, bool isActive = true, CopyStatus existingStatus = CopyStatus.Available,
            ListLogger<BookManagementService>? logger = null, params IInterceptor[] interceptors)
        {
            var db = TestDb.Create(interceptors);
            TestDb.AddUser(db, StaffEmail, role, isActive, fullName: StaffName, userId: StaffId);
            var book = TestDb.AddBook(db, LoanTestData.BookTitle, LoanTestData.BookAuthor, LoanTestData.BookGenre);
            var copy = TestDb.AddCopy(db, book, ExistingInventoryNumber, existingStatus);
            return (db, new BookManagementService(db, new FixedTimeProvider(Now), logger), copy);
        }

        // ---------- Додавання книги ----------

        [Theory]
        [MemberData(nameof(AllowedToAdd), MemberType = typeof(BookManagementTestData))]
        public async Task AddBook_ByLibrarianOrAdmin_SavesBookAuthorsGenresAndAvailableCopy(UserRole role)
        {
            // Arrange
            var (db, service, _) = Arrange(role);

            // Act
            var copy = await service.AddBookAsync(ValidRequest(), StaffId);

            // Assert
            var saved = await db.BookCopies.Include(c => c.Book).ThenInclude(b => b.Authors)
                .Include(c => c.Book).ThenInclude(b => b.Genres)
                .SingleAsync(c => c.InventoryNumber == InventoryNumber);
            Assert.Equal(copy.CopyId, saved.CopyId);
            Assert.Equal(CopyStatus.Available, saved.Status);
            Assert.Equal(Today, saved.AcquiredAt);
            Assert.Equal(Title, saved.Book.Title);
            Assert.Equal(Isbn, saved.Book.Isbn);
            Assert.Equal(Year, saved.Book.PublicationYear);
            Assert.Equal(AuthorName, Assert.Single(saved.Book.Authors).FullName);
            Assert.Equal(GenreName, Assert.Single(saved.Book.Genres).Name);
        }

        [Fact]
        public async Task AddBook_ExistingAuthorAndGenreInOtherCase_AreReusedNotDuplicated()
        {
            // Arrange: автор і жанр уже є в базі (з Arrange)
            var (db, service, _) = Arrange();
            var request = ValidRequest() with
            {
                Authors = [LoanTestData.BookAuthor.ToUpperInvariant()],
                Genres = [LoanTestData.BookGenre.ToLowerInvariant()]
            };

            // Act
            await service.AddBookAsync(request, StaffId);

            // Assert
            Assert.Equal(1, await db.Authors.CountAsync());
            Assert.Equal(1, await db.Genres.CountAsync());
        }

        [Theory]
        [MemberData(nameof(NotAllowedToAdd), MemberType = typeof(BookManagementTestData))]
        public async Task AddBook_NotActiveStaff_IsDeniedAndNothingSaved(UserRole role, bool isActive)
        {
            // Arrange
            var logger = new ListLogger<BookManagementService>();
            var (db, service, _) = Arrange(role, isActive, logger: logger);

            // Act
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AddBookAsync(ValidRequest(), StaffId));

            // Assert
            Assert.Equal(1, await db.Books.CountAsync());
            Assert.Equal(LogLevel.Warning, Assert.Single(logger.Entries).Level);
        }

        [Fact]
        public async Task AddBook_InvalidData_ThrowsWithAllErrorsAndNothingSaved()
        {
            // Arrange
            var (db, service, _) = Arrange();
            var request = ValidRequest() with { Title = "", PublicationYear = 999, Isbn = "12345" };

            // Act
            var ex = await Assert.ThrowsAsync<BookValidationException>(() => service.AddBookAsync(request, StaffId));

            // Assert: користувач бачить усі помилки одразу
            Assert.Equal(3, ex.Errors.Count);
            Assert.Equal(1, await db.Books.CountAsync());
        }

        [Fact]
        public async Task AddBook_ExistingInventoryNumber_IsRejected()
        {
            // Arrange
            var (_, service, _) = Arrange();

            // Act & Assert
            var ex = await Assert.ThrowsAsync<BookManagementException>(
                () => service.AddBookAsync(ValidRequest(ExistingInventoryNumber), StaffId));
            Assert.Contains("inventory number already exists", ex.Message);
        }

        [Fact]
        public async Task AddBook_ExistingIsbn_IsRejected()
        {
            // Arrange: перша книга з цим ISBN
            var (_, service, _) = Arrange();
            await service.AddBookAsync(ValidRequest(), StaffId);

            // Act & Assert: друга книга з тим самим ISBN, але іншим інвентарним номером
            var ex = await Assert.ThrowsAsync<BookManagementException>(
                () => service.AddBookAsync(ValidRequest("INV-09002"), StaffId));
            Assert.Contains("ISBN already exists", ex.Message);
        }

        [Fact]
        public async Task AddBook_Success_LogsInformationWithoutPersonalData()
        {
            // Arrange
            var logger = new ListLogger<BookManagementService>();
            var (_, service, _) = Arrange(logger: logger);

            // Act
            await service.AddBookAsync(ValidRequest(), StaffId);

            // Assert
            var entry = Assert.Single(logger.Entries);
            Assert.Equal(LogLevel.Information, entry.Level);
            Assert.Contains(InventoryNumber, entry.Message);
            Assert.DoesNotContain(StaffEmail, entry.Message);
        }

        [Fact]
        public async Task AddBook_DatabaseError_IsLoggedRethrownAndNothingLeftInContext()
        {
            // Arrange
            var logger = new ListLogger<BookManagementService>();
            var failure = new ThrowOnSaveInterceptor(new InvalidOperationException("connection lost"));
            var (db, service, _) = Arrange(logger: logger, interceptors: failure);
            failure.Enabled = true;

            // Act
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.AddBookAsync(ValidRequest(), StaffId));

            // Assert: незбережена книга не лишилася в контексті
            Assert.DoesNotContain(db.ChangeTracker.Entries(), e => e.State == EntityState.Added);
            Assert.Equal(LogLevel.Error, Assert.Single(logger.Entries).Level);
        }

        // ---------- Списання примірника ----------

        [Fact]
        public async Task WriteOff_ByAdmin_SetsStatusDateAndReasonAndLogs()
        {
            // Arrange
            var logger = new ListLogger<BookManagementService>();
            var (db, service, _) = Arrange(logger: logger);

            // Act
            await service.WriteOffCopyAsync($" {ExistingInventoryNumber} ", WriteOffReason, StaffId);

            // Assert
            var copy = await db.BookCopies.SingleAsync(c => c.InventoryNumber == ExistingInventoryNumber);
            Assert.Equal(CopyStatus.WrittenOff, copy.Status);
            Assert.Equal(Today, copy.WrittenOffAt);
            Assert.Equal(WriteOffReason, copy.WriteOffReason);

            // Аудит: хто і що списав
            var entry = Assert.Single(logger.Entries);
            Assert.Equal(LogLevel.Information, entry.Level);
            Assert.Contains(ExistingInventoryNumber, entry.Message);
            Assert.Contains(StaffId.ToString(), entry.Message);
        }

        // Тест безпеки (лекція 12): списувати може лише активний адміністратор, перевірка в сервісі
        [Theory]
        [MemberData(nameof(NotAllowedToWriteOff), MemberType = typeof(BookManagementTestData))]
        public async Task WriteOff_ByNonAdmin_IsDeniedAndCopyUnchanged(UserRole role, bool isActive)
        {
            // Arrange
            var logger = new ListLogger<BookManagementService>();
            var (db, service, _) = Arrange(role, isActive, logger: logger);

            // Act
            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => service.WriteOffCopyAsync(ExistingInventoryNumber, WriteOffReason, StaffId));

            // Assert
            var copy = await db.BookCopies.SingleAsync(c => c.InventoryNumber == ExistingInventoryNumber);
            Assert.Equal(CopyStatus.Available, copy.Status);
            Assert.Null(copy.WrittenOffAt);
            Assert.Equal(LogLevel.Warning, Assert.Single(logger.Entries).Level);
        }

        [Theory]
        [MemberData(nameof(NotWriteOffableStatuses), MemberType = typeof(BookManagementTestData))]
        public async Task WriteOff_CopyNotAvailable_IsRejected(CopyStatus status)
        {
            // Arrange
            var (_, service, _) = Arrange(existingStatus: status);

            // Act & Assert
            await Assert.ThrowsAsync<BookManagementException>(
                () => service.WriteOffCopyAsync(ExistingInventoryNumber, WriteOffReason, StaffId));
        }

        [Fact]
        public async Task WriteOff_CopyWithActiveLoan_IsRejected()
        {
            // Arrange: статус Available, але є активна видача (InMemory не виконує тригер)
            var (db, service, copy) = Arrange();
            var reader = TestDb.AddUser(db, UserTestData.ReaderEmail);
            TestDb.AddLoan(db, copy, reader, Now.UtcDateTime.AddDays(-3), Today.AddDays(11));

            // Act & Assert
            var ex = await Assert.ThrowsAsync<BookManagementException>(
                () => service.WriteOffCopyAsync(ExistingInventoryNumber, WriteOffReason, StaffId));
            Assert.Contains("Only an available copy", ex.Message);
        }

        [Fact]
        public async Task WriteOff_UnknownInventoryNumber_IsRejected()
        {
            // Arrange
            var (_, service, _) = Arrange();

            // Act & Assert
            await Assert.ThrowsAsync<BookManagementException>(
                () => service.WriteOffCopyAsync(InventoryNumber, WriteOffReason, StaffId));
        }

        [Fact]
        public async Task WriteOff_DatabaseError_IsLoggedRethrownAndCopyRestored()
        {
            // Arrange
            var logger = new ListLogger<BookManagementService>();
            var failure = new ThrowOnSaveInterceptor(new InvalidOperationException("connection lost"));
            var (_, service, copy) = Arrange(logger: logger, interceptors: failure);
            failure.Enabled = true;

            // Act
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.WriteOffCopyAsync(ExistingInventoryNumber, WriteOffReason, StaffId));

            // Assert: зміни відкочено в контексті
            Assert.Equal(CopyStatus.Available, copy.Status);
            Assert.Null(copy.WrittenOffAt);
            Assert.Equal(LogLevel.Error, Assert.Single(logger.Entries).Level);
        }
    }
}
