using BusinessLogic.Services;

namespace SmartLib.Tests.TestData
{
    // Дані для NewBookViewModelTests і WriteOffViewModelTests (поля форми — рядки, як їх вводить користувач)
    public static class NewBookTestData
    {
        public const long UserId = 300;
        public const string Title = "Лісова пісня";
        public const string Authors = " Леся Українка , Іван Франко ";
        public const string Genres = "Драма";
        public const string Year = "2021";
        public const string Isbn = "978-966-03-8001-1";
        public const string Publisher = "А-ба-ба-га-ла-ма-га";
        public const string InventoryNumber = "INV-09001";
        public const string WriteOffReason = "Пошкоджено водою";
        public const string ServiceMessage = "A copy with this inventory number already exists.";

        // Рік, який не є числом
        public static TheoryData<string> NotNumericYears => new()
        {
            "",
            "дві тисячі",
            "2021.5",
            "99999"
        };

        // Помилки сервісу → фрагмент повідомлення у формі
        public static TheoryData<Exception, string> ServiceErrors => new()
        {
            { new BookManagementException(ServiceMessage), ServiceMessage },
            { new BookValidationException(["Year: 1000–2100."]), "Year: 1000–2100." },
            { new UnauthorizedAccessException(), "permission" },
            { new InvalidOperationException(ErrorHandlingTestData.TechnicalMessage), "Could not save the book" }
        };

        // Помилки сервісу при списанні → фрагмент повідомлення
        public static TheoryData<Exception, string> WriteOffErrors => new()
        {
            { new BookManagementException("This copy is already written off."), "already written off" },
            { new UnauthorizedAccessException(), "Only an administrator" },
            { new InvalidOperationException(ErrorHandlingTestData.TechnicalMessage), "Could not save the write-off" }
        };
    }
}
