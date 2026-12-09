using System.ComponentModel;
using System.Runtime.CompilerServices;
using BusinessLogic.Services;

namespace Presentation.ViewModels;

// Списання примірника в панелі адміністратора. Кнопка є лише в цій панелі,
// але право перевіряє сервіс (BookManagementService) — інтерфейс не є захистом
public sealed class WriteOffViewModel : INotifyPropertyChanged
{
    private readonly IBookManagementService _bookService;
    private readonly Func<long> _currentUserId;
    private readonly Func<Task> _onWrittenOff;
    private string _inventoryNumber = string.Empty;
    private string _reason = string.Empty;
    private string _message = string.Empty;
    private bool _isError;
    private bool _isBusy;

    public event PropertyChangedEventHandler? PropertyChanged;

    public WriteOffViewModel(IBookManagementService bookService, Func<long> currentUserId, Func<Task> onWrittenOff)
    {
        _bookService = bookService;
        _currentUserId = currentUserId;
        _onWrittenOff = onWrittenOff;
    }

    public string InventoryNumber { get => _inventoryNumber; set => SetProperty(ref _inventoryNumber, value); }
    public string Reason { get => _reason; set => SetProperty(ref _reason, value); }
    public string Message { get => _message; private set => SetProperty(ref _message, value); }
    public bool IsError { get => _isError; private set => SetProperty(ref _isError, value); }
    public bool IsBusy { get => _isBusy; private set => SetProperty(ref _isBusy, value); }

    public async Task WriteOffAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(InventoryNumber))
        {
            Show("Enter the inventory number of the copy to write off.", isError: true);
            return;
        }

        var number = InventoryNumber.Trim();
        IsBusy = true;
        try
        {
            await _bookService.WriteOffCopyAsync(number, Reason, _currentUserId());
        }
        catch (BookManagementException ex)
        {
            Show(ex.Message, isError: true);
            return;
        }
        catch (UnauthorizedAccessException)
        {
            Show("Only an administrator can write off copies.", isError: true);
            return;
        }
        catch (Exception)
        {
            Show("Could not save the write-off to the database. Try again later.", isError: true);
            return;
        }
        finally
        {
            IsBusy = false;
        }

        InventoryNumber = string.Empty;
        Reason = string.Empty;
        Show($"Copy {number} has been written off.", isError: false);

        // Оновлюємо каталог і показники, але не губимо повідомлення про успіх
        try
        {
            await _onWrittenOff();
        }
        catch (Exception)
        {
            Show($"Copy {number} has been written off. Refresh the dashboard to see the changes.", isError: false);
        }
    }

    private void Show(string message, bool isError)
    {
        Message = message;
        IsError = isError;
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
