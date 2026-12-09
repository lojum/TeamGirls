using System.Windows;
using Presentation.ViewModels;

namespace Presentation.Views
{
    public partial class AdminDashboardWindow : Window
    {
        public AdminDashboardWindow(string currentAdminName, long adminId, AdminDashboardViewModel viewModel)
        {
            InitializeComponent();
            // Id адміністратора потрібен звітам: ReportService перевіряє роль у сервісі
            viewModel.SetCurrentUser(adminId, currentAdminName);
            DataContext = viewModel;
            Loaded += async (_, _) =>
            {
                try
                {
                    await viewModel.LoadAsync();
                }
                catch (Exception)
                {
                    MessageBox.Show("Could not load dashboard data. Try again later.", "Database error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };
        }

        private async void ConfirmWriteOff(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement { DataContext: WriteOffViewModel { IsBusy: false } form })
            {
                return;
            }

            var number = form.InventoryNumber.Trim();
            if (number.Length == 0 ||
                MessageBox.Show(this, $"Write off copy {number}?", "Confirm write-off",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)
            {
                await form.WriteOffAsync();
            }
        }
    }
}
