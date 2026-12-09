using BusinessLogic.Services;
using Domain.Enums;

namespace SmartLib.Tests.TestData
{
    // Дані для BookValidatorTests і BookManagementServiceTests
    public static class BookManagementTestData
    {
        public const long StaffId = 300;
        public const string StaffEmail = "staff@smartlib.ua";
        public const string StaffName = "Юлія Назарова";

        public const string Title = "Лісова пісня";
        public const string AuthorName = "Леся Українка";
        public const string GenreName = "Драма";
        public const short Year = 2021;
        public const string Isbn = "978-966-03-8001-1";
        public const string Publisher = "А-ба-ба-га-ла-ма-га";
        public const string InventoryNumber = "INV-09001";
        public const string ExistingInventoryNumber = "INV-00101";
        public const string WriteOffReason = "Пошкоджено водою";

        public static readonly DateTimeOffset Now = new(2026, 12, 9, 15, 30, 0, TimeSpan.Zero);
        public static readonly DateTime Today = new(2026, 12, 9);

        public static NewBookRequest ValidRequest(string inventoryNumber = InventoryNumber, string? isbn = Isbn) =>
            new(Title, [AuthorName], [GenreName], Year, isbn, Publisher, inventoryNumber);

        // Некоректні дані: запит → фрагмент очікуваного повідомлення про помилку
        public static TheoryData<NewBookRequest, string> InvalidRequests => new()
        {
            { ValidRequest() with { Title = "   " }, "Title" },
            { ValidRequest() with { Title = new string('а', BookValidator.MaxTitleLength + 1) }, "Title" },
            { ValidRequest() with { Authors = [] }, "Authors" },
            { ValidRequest() with { Authors = ["  ", ""] }, "Authors" },
            { ValidRequest() with { Authors = [new string('а', BookValidator.MaxPersonNameLength + 1)] }, "Authors" },
            { ValidRequest() with { Genres = [new string('а', BookValidator.MaxGenreLength + 1)] }, "Genres" },
            { ValidRequest() with { PublicationYear = 999 }, "Year" },
            { ValidRequest() with { PublicationYear = 2101 }, "Year" },
            { ValidRequest() with { Isbn = "12345" }, "ISBN" },
            { ValidRequest() with { Isbn = "978-966-03-ABCD" }, "ISBN" },
            { ValidRequest() with { Publisher = new string('а', BookValidator.MaxPublisherLength + 1) }, "Publisher" },
            { ValidRequest() with { InventoryNumber = "" }, "Inventory number" },
            { ValidRequest() with { InventoryNumber = new string('1', BookValidator.MaxInventoryNumberLength + 1) }, "Inventory number" }
        };

        // Межі, які мають пройти: рік 1000 і 2100, ISBN-10 з X, без ISBN, без жанрів
        public static TheoryData<NewBookRequest> BoundaryValidRequests => new()
        {
            ValidRequest() with { PublicationYear = 1000 },
            ValidRequest() with { PublicationYear = 2100 },
            ValidRequest() with { Isbn = "080442957X" },
            ValidRequest() with { Isbn = "978 966 03 8001 1" },
            ValidRequest() with { Isbn = null },
            ValidRequest() with { Genres = [] },
            ValidRequest() with { Title = new string('а', BookValidator.MaxTitleLength) }
        };

        // Хто може додавати книги: бібліотекар і адміністратор
        public static TheoryData<UserRole> AllowedToAdd => new()
        {
            UserRole.Librarian,
            UserRole.Admin
        };

        // Хто не може додавати: (роль, активний)
        public static TheoryData<UserRole, bool> NotAllowedToAdd => new()
        {
            { UserRole.Reader, true },
            { UserRole.Librarian, false },
            { UserRole.Admin, false }
        };

        // Хто не може списувати: усі, крім активного адміністратора
        public static TheoryData<UserRole, bool> NotAllowedToWriteOff => new()
        {
            { UserRole.Reader, true },
            { UserRole.Librarian, true },
            { UserRole.Admin, false }
        };

        // Примірники, які не можна списати
        public static TheoryData<CopyStatus> NotWriteOffableStatuses => new()
        {
            CopyStatus.OnLoan,
            CopyStatus.Reserved,
            CopyStatus.WrittenOff
        };
    }
}
