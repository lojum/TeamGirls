using System.Windows;
using Presentation.ViewModels;

namespace Presentation.Views;

public partial class NewBookWindow : Window
{
    public NewBookWindow(NewBookViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.Saved += OnSaved;
        Closed += (_, _) => viewModel.Saved -= OnSaved;
    }

    private void OnSaved() => DialogResult = true;
}
