using BusinessLogic.Services;
using SmartLib.IntegrationTests.Infrastructure;
using SmartLib.IntegrationTests.TestData;
using static SmartLib.IntegrationTests.TestData.SeedData;

namespace SmartLib.IntegrationTests.Tests
{
    // Додавання книги і списання примірника на справжній PostgreSQL: DOMAIN, CHECK, представлення каталогу
    [Trait("Category", "Integration")]
    public class BookManagementIntegrationTests : IntegrationTestBase
    {
        private const string CopyStatusSql = "SELECT status::text FROM book_copies WHERE inventory_number = @inv";

        public BookManagementIntegrationTests(PostgresServer server) : base(server)
        {
        }

        [Fact]
        public async Task AddBook_ByLibrarian_AppearsInCatalogView()
        {
            // Arrange
            await using var context = Db.CreateContext();
            var service = new BookManagementService(context, TimeProvider.System);
            var librarianId = await UserIdAsync(LibrarianEmail);

            // Act
            await service.AddBookAsync(BookManagementTestData.Request, librarianId);

            // Assert: книга видна в каталозі (представлення v_book_catalog) з одним вільним примірником
            await using var readContext = Db.CreateContext();
            var book = Assert.Single(await new BookService(readContext).SearchBooksAsync(BookManagementTestData.Title));
            Assert.Equal(1, book.TotalCopies);
            Assert.Equal(1, book.AvailableCopies);
            Assert.Contains(BookManagementTestData.Author, book.Authors);
            Assert.Equal("available", await Db.ScalarAsync<string>(CopyStatusSql, ("inv", BookManagementTestData.InventoryNumber)));
        }

        [Fact]
        public async Task WriteOff_ByAdmin_SatisfiesCheckAndLeavesCatalog()
        {
            // Arrange
            await using var context = Db.CreateContext();
            var service = new BookManagementService(context, TimeProvider.System);
            var adminId = await UserIdAsync(AdminEmail);

            // Act
            await service.WriteOffCopyAsync(AvailableInventory, BookManagementTestData.WriteOffReason, adminId);

            // Assert: статус і дата списання збережені разом (CHECK ck_writeoff_consistent)
            Assert.Equal("written_off", await Db.ScalarAsync<string>(CopyStatusSql, ("inv", AvailableInventory)));
            Assert.Equal(1L, await Db.ScalarAsync<long>(
                "SELECT count(*) FROM book_copies WHERE inventory_number = @inv AND written_off_at IS NOT NULL",
                ("inv", AvailableInventory)));
        }

        // Тест безпеки на справжній базі: бібліотекар не може списати примірник
        [Fact]
        public async Task WriteOff_ByLibrarian_IsDeniedAndCopyStaysAvailable()
        {
            // Arrange
            await using var context = Db.CreateContext();
            var service = new BookManagementService(context, TimeProvider.System);
            var librarianId = await UserIdAsync(LibrarianEmail);

            // Act
            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => service.WriteOffCopyAsync(AvailableInventory, BookManagementTestData.WriteOffReason, librarianId));

            // Assert
            Assert.Equal("available", await Db.ScalarAsync<string>(CopyStatusSql, ("inv", AvailableInventory)));
        }

        [Fact]
        public async Task WriteOff_CopyOnLoan_IsRejected()
        {
            // Arrange
            await using var context = Db.CreateContext();
            var service = new BookManagementService(context, TimeProvider.System);
            var adminId = await UserIdAsync(AdminEmail);

            // Act & Assert
            await Assert.ThrowsAsync<BookManagementException>(
                () => service.WriteOffCopyAsync(LoanedInventory, BookManagementTestData.WriteOffReason, adminId));
            Assert.Equal("on_loan", await Db.ScalarAsync<string>(CopyStatusSql, ("inv", LoanedInventory)));
        }

        private Task<long> UserIdAsync(string email) =>
            Db.ScalarAsync<long>("SELECT user_id FROM users WHERE email = @email", ("email", email));
    }
}
