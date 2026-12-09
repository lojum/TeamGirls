using BusinessLogic.Services;

namespace SmartLib.IntegrationTests.TestData
{
    // Дані для BookManagementIntegrationTests
    public static class BookManagementTestData
    {
        public const string Title = "Лісова пісня";
        public const string Author = "Леся Українка";
        public const string InventoryNumber = "INV-09001";
        public const string WriteOffReason = "Пошкоджено водою";

        public static NewBookRequest Request =>
            new(Title, [Author], ["Драма"], 2021, "978-0-306-40615-7", "А-ба-ба-га-ла-ма-га", InventoryNumber);
    }
}
