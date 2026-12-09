using Presentation.ViewModels;
using SmartLib.Tests.Helpers;
using SmartLib.Tests.TestData;
using static SmartLib.Tests.TestData.NewBookTestData;

namespace SmartLib.Tests.ViewModels
{
    [Trait("Category", "Unit")]
    public class WriteOffViewModelTests
    {
        private static (WriteOffViewModel ViewModel, FakeBookManagementService Service, Func<int> RefreshCount) Arrange()
        {
            var service = new FakeBookManagementService();
            var refreshes = 0;
            var viewModel = new WriteOffViewModel(service, () => UserId, () =>
            {
                refreshes++;
                return Task.CompletedTask;
            });
            return (viewModel, service, () => refreshes);
        }

        [Fact]
        public async Task WriteOff_Success_CallsServiceClearsFormAndRefreshes()
        {
            // Arrange
            var (viewModel, service, refreshCount) = Arrange();
            viewModel.InventoryNumber = $" {InventoryNumber} ";
            viewModel.Reason = WriteOffReason;

            // Act
            await viewModel.WriteOffAsync();

            // Assert: передано номер без пробілів, причину й id адміністратора; дані панелі оновлено
            Assert.Equal((InventoryNumber, (string?)WriteOffReason, UserId), service.LastWriteOff);
            Assert.False(viewModel.IsError);
            Assert.Contains("has been written off", viewModel.Message);
            Assert.Equal(string.Empty, viewModel.InventoryNumber);
            Assert.Equal(1, refreshCount());
        }

        [Fact]
        public async Task WriteOff_EmptyInventoryNumber_DoesNotCallService()
        {
            // Arrange
            var (viewModel, service, _) = Arrange();

            // Act
            await viewModel.WriteOffAsync();

            // Assert
            Assert.Null(service.LastWriteOff);
            Assert.True(viewModel.IsError);
        }

        [Theory]
        [MemberData(nameof(WriteOffErrors), MemberType = typeof(NewBookTestData))]
        public async Task WriteOff_ServiceError_ShowsFriendlyMessageAndDoesNotRefresh(Exception error, string expected)
        {
            // Arrange
            var (viewModel, service, refreshCount) = Arrange();
            viewModel.InventoryNumber = InventoryNumber;
            service.ExceptionToThrow = error;

            // Act
            await viewModel.WriteOffAsync();

            // Assert
            Assert.True(viewModel.IsError);
            Assert.Contains(expected, viewModel.Message);
            Assert.DoesNotContain(ErrorHandlingTestData.TechnicalMessage, viewModel.Message);
            Assert.Equal(InventoryNumber, viewModel.InventoryNumber);
            Assert.Equal(0, refreshCount());
        }
    }
}
