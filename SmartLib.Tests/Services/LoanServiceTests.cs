using BusinessLogic.Services;
using DataAccess;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using SmartLib.Tests.Helpers;
using SmartLib.Tests.TestData;
using static SmartLib.Tests.TestData.LoanTestData;

namespace SmartLib.Tests.Services
{
    [Trait("Category", "Unit")]
    public class LoanServiceTests
    {
        private static (SmartLibDbContext Db, LoanService Service, BookCopy Copy) Arrange(
            CopyStatus copyStatus = CopyStatus.Available, bool readerActive = true,
            UserRole issuerRole = UserRole.Librarian, bool issuerActive = true,
            ListLogger<LoanService>? logger = null, params IInterceptor[] interceptors)
        {
            var db = TestDb.Create(interceptors);
            TestDb.AddUser(db, UserTestData.ReaderEmail, isActive: readerActive);
            TestDb.AddUser(db, UserTestData.LibrarianEmail, issuerRole, issuerActive,
                fullName: UserTestData.LibrarianName, userId: LibrarianId);
            var book = TestDb.AddBook(db, BookTitle, BookAuthor, BookGenre);
            var copy = TestDb.AddCopy(db, book, InventoryNumber, copyStatus);
            return (db, new LoanService(db, new FixedTimeProvider(Now), logger), copy);
        }

        [Fact]
        public async Task IssueBook_AvailableCopy_CreatesLoanWithDueDateIn14Days()
        {
            // Arrange
            var (db, service, copy) = Arrange();

            // Act
            var loan = await service.IssueBookAsync(InventoryNumber, UserTestData.ReaderEmail, LibrarianId);

            // Assert
            var saved = await db.Loans.SingleAsync();
            Assert.Equal(loan.LoanId, saved.LoanId);
            Assert.Equal(copy.CopyId, saved.CopyId);
            Assert.Equal(LibrarianId, saved.LibrarianId);
            Assert.Equal(Now.UtcDateTime, saved.LoanedAt);
            Assert.Equal(ExpectedDueDate, saved.DueDate);
            Assert.Null(saved.ReturnedAt);
        }

        [Fact]
        public async Task IssueBook_Success_RaisesBookLoanedEvent()
        {
            // Arrange
            var (_, service, _) = Arrange();
            LoanEventArgs? raised = null;
            service.BookLoaned += (_, e) => raised = e;

            // Act
            await service.IssueBookAsync(InventoryNumber, UserTestData.ReaderEmail, LibrarianId);

            // Assert
            Assert.NotNull(raised);
            Assert.Equal(BookTitle, raised.BookTitle);
            Assert.Equal(UserTestData.ReaderName, raised.ReaderName);
        }

        [Fact]
        public async Task IssueBook_EmailInDifferentCase_FindsReader()
        {
            // Arrange
            var (db, service, _) = Arrange();

            // Act
            await service.IssueBookAsync($" {InventoryNumber} ", "  OLENA.B@gmail.com ", LibrarianId);

            // Assert
            Assert.Equal(1, await db.Loans.CountAsync());
        }

        [Fact]
        public async Task IssueBook_UnknownReader_Throws()
        {
            // Arrange
            var (_, service, _) = Arrange();

            // Act
            var ex = await Assert.ThrowsAsync<LoanException>(
                () => service.IssueBookAsync(InventoryNumber, UserTestData.UnknownEmail, LibrarianId));

            // Assert
            Assert.Contains(ReaderNotFoundMessage, ex.Message);
        }

        [Fact]
        public async Task IssueBook_EmailOfLibrarian_IsNotTreatedAsReader()
        {
            // Arrange
            var (_, service, _) = Arrange();

            // Act & Assert
            await Assert.ThrowsAsync<LoanException>(
                () => service.IssueBookAsync(InventoryNumber, UserTestData.LibrarianEmail, LibrarianId));
        }

        [Fact]
        public async Task IssueBook_InactiveReader_Throws()
        {
            // Arrange
            var (db, service, _) = Arrange(readerActive: false);

            // Act
            var ex = await Assert.ThrowsAsync<LoanException>(
                () => service.IssueBookAsync(InventoryNumber, UserTestData.ReaderEmail, LibrarianId));

            // Assert
            Assert.Contains(InactiveReaderMessage, ex.Message);
            Assert.Empty(db.Loans);
        }

        [Fact]
        public async Task IssueBook_UnknownInventoryNumber_Throws()
        {
            // Arrange
            var (_, service, _) = Arrange();

            // Act
            var ex = await Assert.ThrowsAsync<LoanException>(
                () => service.IssueBookAsync(UnknownInventoryNumber, UserTestData.ReaderEmail, LibrarianId));

            // Assert
            Assert.Contains(CopyNotFoundMessage, ex.Message);
        }

        [Theory]
        [MemberData(nameof(UnavailableStatuses), MemberType = typeof(LoanTestData))]
        public async Task IssueBook_CopyNotAvailable_Throws(CopyStatus status)
        {
            // Arrange
            var (db, service, _) = Arrange(status);

            // Act & Assert
            await Assert.ThrowsAsync<LoanException>(
                () => service.IssueBookAsync(InventoryNumber, UserTestData.ReaderEmail, LibrarianId));
            Assert.Empty(db.Loans);
        }

        [Fact]
        public async Task IssueBook_SameCopyTwice_SecondCallThrows()
        {
            // Arrange
            var (db, service, _) = Arrange();
            await service.IssueBookAsync(InventoryNumber, UserTestData.ReaderEmail, LibrarianId);

            // Act & Assert
            await Assert.ThrowsAsync<LoanException>(
                () => service.IssueBookAsync(InventoryNumber, UserTestData.ReaderEmail, LibrarianId));
            Assert.Equal(1, await db.Loans.CountAsync());
        }

        [Fact]
        public async Task IssueBook_Failure_DoesNotRaiseEvent()
        {
            // Arrange
            var (_, service, _) = Arrange(CopyStatus.WrittenOff);
            var raised = false;
            service.BookLoaned += (_, _) => raised = true;

            // Act
            await Assert.ThrowsAsync<LoanException>(
                () => service.IssueBookAsync(InventoryNumber, UserTestData.ReaderEmail, LibrarianId));

            // Assert
            Assert.False(raised);
        }

        [Theory]
        [MemberData(nameof(EmptyInputs), MemberType = typeof(LoanTestData))]
        public async Task IssueBook_EmptyInput_Throws(string inventoryNumber, string email)
        {
            // Arrange
            var (_, service, _) = Arrange();

            // Act & Assert
            await Assert.ThrowsAsync<LoanException>(
                () => service.IssueBookAsync(inventoryNumber, email, LibrarianId));
        }

        [Theory]
        [MemberData(nameof(CustomDurations), MemberType = typeof(LoanTestData))]
        public async Task IssueBook_CustomDuration_SetsDueDate(int loanDays, DateTime expectedDueDate)
        {
            // Arrange
            var (db, service, _) = Arrange();

            // Act
            await service.IssueBookAsync(InventoryNumber, UserTestData.ReaderEmail, LibrarianId, loanDays);

            // Assert
            Assert.Equal(expectedDueDate, (await db.Loans.SingleAsync()).DueDate);
        }

        [Theory]
        [MemberData(nameof(InvalidDurations), MemberType = typeof(LoanTestData))]
        public async Task IssueBook_InvalidDuration_Throws(int loanDays)
        {
            // Arrange
            var (db, service, _) = Arrange();

            // Act
            var ex = await Assert.ThrowsAsync<LoanException>(
                () => service.IssueBookAsync(InventoryNumber, UserTestData.ReaderEmail, LibrarianId, loanDays));

            // Assert
            Assert.Contains(InvalidDurationMessage, ex.Message);
            Assert.Empty(db.Loans);
        }

        [Theory]
        [MemberData(nameof(NotAllowedIssuers), MemberType = typeof(LoanTestData))]
        public async Task IssueBook_IssuerIsNotActiveLibrarian_Throws(UserRole issuerRole, bool issuerActive)
        {
            // Arrange
            var (db, service, _) = Arrange(issuerRole: issuerRole, issuerActive: issuerActive);

            // Act
            var ex = await Assert.ThrowsAsync<LoanException>(
                () => service.IssueBookAsync(InventoryNumber, UserTestData.ReaderEmail, LibrarianId));

            // Assert
            Assert.Contains(NotLibrarianMessage, ex.Message);
            Assert.Empty(db.Loans);
        }

        [Fact]
        public async Task IssueBook_UnknownLibrarianId_Throws()
        {
            // Arrange
            var (db, service, _) = Arrange();

            // Act
            var ex = await Assert.ThrowsAsync<LoanException>(
                () => service.IssueBookAsync(InventoryNumber, UserTestData.ReaderEmail, UnknownLibrarianId));

            // Assert
            Assert.Contains(NotLibrarianMessage, ex.Message);
            Assert.Empty(db.Loans);
        }

        // Інший бібліотекар встиг видати примірник між перевіркою і збереженням: база відхиляє другу видачу
        [Fact]
        public async Task IssueBook_CopyTakenConcurrently_ThrowsFriendlyLoanException()
        {
            // Arrange
            var logger = new ListLogger<LoanService>();
            var failure = new ThrowOnSaveInterceptor(new DbUpdateException("duplicate", new Npgsql.PostgresException(
                "duplicate key", "ERROR", "ERROR", Npgsql.PostgresErrorCodes.UniqueViolation,
                constraintName: "ux_loans_one_active_per_copy")));
            var (db, service, _) = Arrange(logger: logger, interceptors: failure);
            failure.Enabled = true;

            // Act
            var ex = await Assert.ThrowsAsync<LoanException>(
                () => service.IssueBookAsync(InventoryNumber, UserTestData.ReaderEmail, LibrarianId));

            // Assert: зрозуміле повідомлення, невдала видача не лишилася в контексті, подія записана в журнал
            Assert.Contains(CopyJustIssuedMessage, ex.Message);
            Assert.IsType<DbUpdateException>(ex.InnerException);
            Assert.DoesNotContain(db.ChangeTracker.Entries<Loan>(), e => e.State == EntityState.Added);
            Assert.Contains(logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains(InventoryNumber));
        }

        [Fact]
        public async Task IssueBook_UnexpectedDatabaseError_IsLoggedAndRethrown()
        {
            // Arrange
            var logger = new ListLogger<LoanService>();
            var failure = new ThrowOnSaveInterceptor(new InvalidOperationException("connection lost"));
            var (db, service, _) = Arrange(logger: logger, interceptors: failure);
            failure.Enabled = true;

            // Act
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.IssueBookAsync(InventoryNumber, UserTestData.ReaderEmail, LibrarianId));

            // Assert
            Assert.DoesNotContain(db.ChangeTracker.Entries<Loan>(), e => e.State == EntityState.Added);
            var error = Assert.Single(logger.Entries, e => e.Level == LogLevel.Error);
            Assert.IsType<InvalidOperationException>(error.Exception);
        }

        [Fact]
        public async Task IssueBook_Success_WritesInformationToLog()
        {
            // Arrange
            var logger = new ListLogger<LoanService>();
            var (_, service, _) = Arrange(logger: logger);

            // Act
            await service.IssueBookAsync(InventoryNumber, UserTestData.ReaderEmail, LibrarianId);

            // Assert
            var entry = Assert.Single(logger.Entries);
            Assert.Equal(LogLevel.Information, entry.Level);
            Assert.Contains(InventoryNumber, entry.Message);
            Assert.Contains(LibrarianId.ToString(), entry.Message);
        }

        [Fact]
        public async Task IssueBook_RejectedByBusinessRule_WritesWarningToLog()
        {
            // Arrange
            var logger = new ListLogger<LoanService>();
            var (_, service, _) = Arrange(CopyStatus.WrittenOff, logger: logger);

            // Act
            await Assert.ThrowsAsync<LoanException>(
                () => service.IssueBookAsync(InventoryNumber, UserTestData.ReaderEmail, LibrarianId));

            // Assert
            var entry = Assert.Single(logger.Entries);
            Assert.Equal(LogLevel.Warning, entry.Level);
        }

        // Повернення: примірник уже виданий читачу (InMemory не виконує тригер, тому статус ставимо самі)
        private static (SmartLibDbContext Db, LoanService Service, Loan Loan) ArrangeReturn(
            DateTime? dueDate = null, UserRole issuerRole = UserRole.Librarian, bool issuerActive = true,
            ListLogger<LoanService>? logger = null, params IInterceptor[] interceptors)
        {
            var (db, service, copy) = Arrange(CopyStatus.OnLoan, issuerRole: issuerRole, issuerActive: issuerActive,
                logger: logger, interceptors: interceptors);
            var reader = db.Users.Single(u => u.Email == UserTestData.ReaderEmail);
            var loan = TestDb.AddLoan(db, copy, reader, ReturnLoanedAt, dueDate ?? ExpectedDueDate);
            return (db, service, loan);
        }

        [Fact]
        public async Task ReturnBook_ActiveLoan_SetsReturnedAtToNow()
        {
            // Arrange
            var (db, service, loan) = ArrangeReturn();

            // Act
            var returned = await service.ReturnBookAsync(InventoryNumber, LibrarianId);

            // Assert
            Assert.Equal(loan.LoanId, returned.LoanId);
            Assert.Equal(Now.UtcDateTime, (await db.Loans.SingleAsync()).ReturnedAt);
        }

        [Theory]
        [MemberData(nameof(ReturnOverdueCases), MemberType = typeof(LoanTestData))]
        public async Task ReturnBook_RaisesEventWithDaysOverdue(DateTime dueDate, int expectedDaysOverdue)
        {
            // Arrange
            var (_, service, _) = ArrangeReturn(dueDate);
            ReturnEventArgs? raised = null;
            service.BookReturned += (_, e) => raised = e;

            // Act
            await service.ReturnBookAsync($" {InventoryNumber} ", LibrarianId);

            // Assert
            Assert.NotNull(raised);
            Assert.Equal(BookTitle, raised.BookTitle);
            Assert.Equal(UserTestData.ReaderName, raised.ReaderName);
            Assert.Equal(expectedDaysOverdue, raised.DaysOverdue);
        }

        [Fact]
        public async Task ReturnBook_CopyNotOnLoan_ThrowsAndRaisesNoEvent()
        {
            // Arrange: примірник є, але активної видачі немає
            var (_, service, _) = Arrange();
            var raised = false;
            service.BookReturned += (_, _) => raised = true;

            // Act
            var ex = await Assert.ThrowsAsync<LoanException>(
                () => service.ReturnBookAsync(InventoryNumber, LibrarianId));

            // Assert
            Assert.Contains(NotOnLoanMessage, ex.Message);
            Assert.False(raised);
        }

        [Fact]
        public async Task ReturnBook_AlreadyReturned_Throws()
        {
            // Arrange
            var (_, service, _) = ArrangeReturn();
            await service.ReturnBookAsync(InventoryNumber, LibrarianId);

            // Act & Assert: повторне повернення того самого примірника
            var ex = await Assert.ThrowsAsync<LoanException>(
                () => service.ReturnBookAsync(InventoryNumber, LibrarianId));
            Assert.Contains(NotOnLoanMessage, ex.Message);
        }

        [Fact]
        public async Task ReturnBook_UnknownInventoryNumber_Throws()
        {
            // Arrange
            var (_, service, _) = ArrangeReturn();

            // Act
            var ex = await Assert.ThrowsAsync<LoanException>(
                () => service.ReturnBookAsync(UnknownInventoryNumber, LibrarianId));

            // Assert
            Assert.Contains(CopyNotFoundMessage, ex.Message);
        }

        [Theory]
        [MemberData(nameof(EmptyInventoryNumbers), MemberType = typeof(LoanTestData))]
        public async Task ReturnBook_EmptyInventoryNumber_Throws(string inventoryNumber)
        {
            // Arrange
            var (db, service, _) = ArrangeReturn();

            // Act & Assert
            await Assert.ThrowsAsync<LoanException>(() => service.ReturnBookAsync(inventoryNumber, LibrarianId));
            Assert.Null((await db.Loans.SingleAsync()).ReturnedAt);
        }

        // Повертати може лише активний бібліотекар: читач, адміністратор і неактивний бібліотекар отримують відмову
        [Theory]
        [MemberData(nameof(NotAllowedIssuers), MemberType = typeof(LoanTestData))]
        public async Task ReturnBook_NotActiveLibrarian_IsDenied(UserRole role, bool isActive)
        {
            // Arrange
            var (db, service, _) = ArrangeReturn(issuerRole: role, issuerActive: isActive);

            // Act
            var ex = await Assert.ThrowsAsync<LoanException>(
                () => service.ReturnBookAsync(InventoryNumber, LibrarianId));

            // Assert: видача лишилася активною
            Assert.Contains(NotLibrarianReturnMessage, ex.Message);
            Assert.Null((await db.Loans.SingleAsync()).ReturnedAt);
        }

        [Fact]
        public async Task ReturnBook_UnknownLibrarianId_IsDenied()
        {
            // Arrange
            var (_, service, _) = ArrangeReturn();

            // Act
            var ex = await Assert.ThrowsAsync<LoanException>(
                () => service.ReturnBookAsync(InventoryNumber, UnknownLibrarianId));

            // Assert
            Assert.Contains(NotLibrarianReturnMessage, ex.Message);
        }

        [Fact]
        public async Task ReturnBook_Success_WritesInformationWithoutPersonalData()
        {
            // Arrange
            var logger = new ListLogger<LoanService>();
            var (_, service, _) = ArrangeReturn(logger: logger);

            // Act
            await service.ReturnBookAsync(InventoryNumber, LibrarianId);

            // Assert
            var entry = Assert.Single(logger.Entries);
            Assert.Equal(LogLevel.Information, entry.Level);
            Assert.Contains(InventoryNumber, entry.Message);
            Assert.DoesNotContain(UserTestData.ReaderEmail, entry.Message);
            Assert.DoesNotContain(UserTestData.ReaderName, entry.Message);
        }

        [Fact]
        public async Task ReturnBook_DatabaseError_IsLoggedRethrownAndLoanStaysActive()
        {
            // Arrange
            var logger = new ListLogger<LoanService>();
            var failure = new ThrowOnSaveInterceptor(new InvalidOperationException("connection lost"));
            var (_, service, loan) = ArrangeReturn(logger: logger, interceptors: failure);
            failure.Enabled = true;

            // Act
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ReturnBookAsync(InventoryNumber, LibrarianId));

            // Assert: зміна відкочена в контексті, збій записано в журнал
            Assert.Null(loan.ReturnedAt);
            var error = Assert.Single(logger.Entries, e => e.Level == LogLevel.Error);
            Assert.IsType<InvalidOperationException>(error.Exception);
        }

        [Fact]
        public async Task GetActiveLoans_ReturnsOnlyReadersUnreturnedLoans()
        {
            // Arrange: видача читача, повернена видача та видача іншого читача
            var (db, service, copy) = Arrange();
            var reader = await db.Users.SingleAsync(u => u.Email == UserTestData.ReaderEmail);
            var other = TestDb.AddUser(db, LibrarianTestData.SecondReaderEmail);
            var book = await db.Books.SingleAsync();
            var returnedCopy = TestDb.AddCopy(db, book, LibrarianTestData.LoanedInventory);
            var otherCopy = TestDb.AddCopy(db, book, LibrarianTestData.WrittenOffInventory);
            TestDb.AddLoan(db, copy, reader, Now.UtcDateTime, ExpectedDueDate);
            TestDb.AddLoan(db, returnedCopy, reader, Now.UtcDateTime, ExpectedDueDate, Now.UtcDateTime.AddDays(1));
            TestDb.AddLoan(db, otherCopy, other, Now.UtcDateTime, ExpectedDueDate);

            // Act
            var loans = await service.GetActiveLoansAsync(reader.UserId);

            // Assert
            var loan = Assert.Single(loans);
            Assert.Equal(InventoryNumber, loan.InventoryNumber);
            Assert.Equal(BookTitle, loan.BookTitle);
            Assert.Equal(book.BookId, loan.BookId);
            Assert.Equal(ExpectedDueDate, loan.DueDate);
        }
    }
}
