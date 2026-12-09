using Domain.Enums;

namespace SmartLib.Tests.TestData
{
    public static class LoanTestData
    {
        public const long LibrarianId = 100;
        public const string InventoryNumber = "INV-00101";
        public const string UnknownInventoryNumber = "INV-99999";
        public const string BookTitle = "Кобзар";
        public const string BookAuthor = "Тарас Шевченко";
        public const string BookGenre = "Поезія";

        // Фіксований «зараз» і очікуваний термін повернення через 14 днів
        public static readonly DateTimeOffset Now = new(2026, 10, 28, 15, 30, 0, TimeSpan.Zero);
        public static readonly DateTime ExpectedDueDate = new(2026, 11, 11);

        // Фрагменти повідомлень LoanException
        public const string ReaderNotFoundMessage = "Reader with this email was not found";
        public const string InactiveReaderMessage = "inactive";
        public const string CopyNotFoundMessage = "No book copy found";
        public const string NotLibrarianMessage = "Only an active librarian can issue books";
        public const string CopyJustIssuedMessage = "has just been issued to another reader";

        // Хто не має права видавати книги: (роль, активний). Бібліотекар додається з ідентифікатором LibrarianId
        public static TheoryData<UserRole, bool> NotAllowedIssuers => new()
        {
            { UserRole.Reader, true },
            { UserRole.Admin, true },
            { UserRole.Librarian, false }
        };

        // Ідентифікатор, якого немає в базі
        public const long UnknownLibrarianId = 999;

        // Статуси, у яких примірник видати не можна
        public static TheoryData<CopyStatus> UnavailableStatuses => new()
        {
            CopyStatus.OnLoan,
            CopyStatus.Reserved,
            CopyStatus.WrittenOff
        };

        // Нестандартний термін видачі (днів) і очікувана дата повернення від Now
        public static TheoryData<int, DateTime> CustomDurations => new()
        {
            { 7, new DateTime(2026, 11, 4) },
            { 21, new DateTime(2026, 11, 18) },
            { 30, new DateTime(2026, 11, 27) }
        };

        // Термін поза межами 1..60 днів
        public static TheoryData<int> InvalidDurations => new()
        {
            0,
            -1,
            61
        };

        public const string InvalidDurationMessage = "Loan duration must be between 1 and 60 days";

        // Повернення: повідомлення сервісу
        public const string NotOnLoanMessage = "This copy is not on loan";
        public const string NotLibrarianReturnMessage = "Only an active librarian can return books";

        // Видача для перевірки повернення: видано за 10 днів до Now
        public static readonly DateTime ReturnLoanedAt = new(2026, 10, 18, 9, 0, 0, DateTimeKind.Utc);

        // Термін повернення відносно Now (28.10) і очікувана кількість днів запізнення
        public static TheoryData<DateTime, int> ReturnOverdueCases => new()
        {
            { new DateTime(2026, 11, 1), 0 },   // повернули раніше терміну
            { new DateTime(2026, 10, 28), 0 },  // повернули в останній день
            { new DateTime(2026, 10, 27), 1 },  // на 1 день пізніше
            { new DateTime(2026, 10, 18), 10 }  // на 10 днів пізніше
        };

        // Порожній інвентарний номер при поверненні
        public static TheoryData<string> EmptyInventoryNumbers => new()
        {
            "",
            "   "
        };

        // Порожній інвентарний номер або email
        public static TheoryData<string, string> EmptyInputs => new()
        {
            { "", UserTestData.ReaderEmail },
            { "   ", UserTestData.ReaderEmail },
            { InventoryNumber, "" },
            { InventoryNumber, "   " }
        };
    }
}
