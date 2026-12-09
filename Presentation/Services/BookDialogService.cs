using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Presentation.ViewModels;
using Presentation.Views;

namespace Presentation.Services;

public sealed class BookDialogService : IBookDialogService
{
    private readonly IServiceScopeFactory _scopeFactory;

    public BookDialogService(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public bool ShowNewBookDialog(long userId)
    {
        // Окремий scope: у вікна власний DbContext, як і в інших вікон (WindowNavigationService)
        using var scope = _scopeFactory.CreateScope();
        var viewModel = scope.ServiceProvider.GetRequiredService<NewBookViewModel>();
        viewModel.SetUser(userId);

        var window = new NewBookWindow(viewModel) { Owner = Application.Current.MainWindow };
        window.ShowDialog();
        return viewModel.IsSaved;
    }
}
