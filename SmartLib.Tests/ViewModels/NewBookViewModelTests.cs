using Presentation.ViewModels;
using SmartLib.Tests.Helpers;
using SmartLib.Tests.TestData;
using static SmartLib.Tests.TestData.NewBookTestData;

namespace SmartLib.Tests.ViewModels
{
    [Trait("Category", "Unit")]
    public class NewBookViewModelTests
    {
        private static (NewBookViewModel ViewModel, FakeBookManagementService Service) Arrange()
        {
            var service = new FakeBookManagementService();
            var viewModel = new NewBookViewModel(service)
            {
                Title = Title,
                Authors = Authors,
                Genres = Genres,
                Year = Year,
                Isbn = Isbn,
                Publisher = Publisher,
                InventoryNumber = InventoryNumber
            };
            viewModel.SetUser(UserId);
            return (viewModel, service);
        }

        [Fact]
        public async Task Save_ValidForm_SendsRequestAndClosesWindow()
        {
            // Arrange
            var (viewModel, service) = Arrange();
            var saved = false;
            viewModel.Saved += () => saved = true;

            // Act
            await viewModel.SaveAsync();

            // Assert: автори розділено за комами, пробіли прибрано, передано id користувача
            var (request, userId) = service.LastAdd!.Value;
            Assert.Equal(UserId, userId);
            Assert.Equal(["Леся Українка", "Іван Франко"], request.Authors);
            Assert.Equal(2021, request.PublicationYear);
            Assert.True(viewModel.IsSaved);
            Assert.True(saved);
            Assert.False(viewModel.HasErrors);
        }

        // Некоректні дані не йдуть у сервіс: помилки показуються одразу, з назвою поля
        [Fact]
        public async Task Save_InvalidFields_ShowsAllErrorsWithoutCallingService()
        {
            // Arrange
            var (viewModel, service) = Arrange();
            viewModel.Title = "";
            viewModel.Isbn = "12345";
            viewModel.Year = "999";

            // Act
            await viewModel.SaveAsync();

            // Assert
            Assert.Null(service.LastAdd);
            Assert.True(viewModel.HasErrors);
            Assert.Contains("Title", viewModel.ErrorText);
            Assert.Contains("ISBN", viewModel.ErrorText);
            Assert.Contains("Year", viewModel.ErrorText);
            Assert.False(viewModel.IsSaved);
        }

        [Theory]
        [MemberData(nameof(NotNumericYears), MemberType = typeof(NewBookTestData))]
        public async Task Save_YearNotNumber_ShowsYearError(string year)
        {
            // Arrange
            var (viewModel, service) = Arrange();
            viewModel.Year = year;

            // Act
            await viewModel.SaveAsync();

            // Assert
            Assert.Null(service.LastAdd);
            Assert.StartsWith("Year", viewModel.ErrorText);
        }

        [Theory]
        [MemberData(nameof(ServiceErrors), MemberType = typeof(NewBookTestData))]
        public async Task Save_ServiceError_ShowsFriendlyMessageAndKeepsWindowOpen(Exception error, string expected)
        {
            // Arrange
            var (viewModel, service) = Arrange();
            service.ExceptionToThrow = error;

            // Act
            await viewModel.SaveAsync();

            // Assert: технічний текст винятку користувач не бачить
            Assert.Contains(expected, viewModel.ErrorText);
            Assert.DoesNotContain(ErrorHandlingTestData.TechnicalMessage, viewModel.ErrorText);
            Assert.False(viewModel.IsSaved);
            Assert.False(viewModel.IsBusy);
        }
    }
}
