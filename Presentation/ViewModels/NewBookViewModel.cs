using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using BusinessLogic.Services;
using Presentation.Commands;

namespace Presentation.ViewModels;

// Форма «New Book»: ті самі правила, що й у сервісі (BookValidator), показуємо одразу, до запиту в базу
public sealed class NewBookViewModel : INotifyPropertyChanged
{
    private readonly IBookManagementService _bookService;
    private long _userId;
    private string _title = string.Empty;
    private string _authors = string.Empty;
    private string _genres = string.Empty;
    private string _year = string.Empty;
    private string _isbn = string.Empty;
    private string _publisher = string.Empty;
    private string _inventoryNumber = string.Empty;
    private string _errorText = string.Empty;
    private bool _isBusy;

    public event PropertyChangedEventHandler? PropertyChanged;

    // Вікно закривається після збереження; Cancel закриває його саме (IsCancel у XAML)
    public event Action? Saved;

    public NewBookViewModel(IBookManagementService bookService)
    {
        _bookService = bookService;
        SaveCommand = new RelayCommand(async _ => await SaveAsync(), _ => !IsBusy);
    }

    public string Title { get => _title; set => SetProperty(ref _title, value); }

    // Автори й жанри вводяться через кому: «Іван Франко, Леся Українка»
    public string Authors { get => _authors; set => SetProperty(ref _authors, value); }
    public string Genres { get => _genres; set => SetProperty(ref _genres, value); }
    public string Year { get => _year; set => SetProperty(ref _year, value); }
    public string Isbn { get => _isbn; set => SetProperty(ref _isbn, value); }
    public string Publisher { get => _publisher; set => SetProperty(ref _publisher, value); }
    public string InventoryNumber { get => _inventoryNumber; set => SetProperty(ref _inventoryNumber, value); }

    // Усі помилки — кожна з нового рядка, з назвою поля: «Year: 1000–2100.»
    public string ErrorText
    {
        get => _errorText;
        private set
        {
            if (SetProperty(ref _errorText, value))
            {
                OnPropertyChanged(nameof(HasErrors));
            }
        }
    }

    public bool HasErrors => ErrorText.Length > 0;
    public bool IsBusy { get => _isBusy; private set => SetProperty(ref _isBusy, value); }
    public bool IsSaved { get; private set; }

    public ICommand SaveCommand { get; }

    public void SetUser(long userId) => _userId = userId;

    public async Task SaveAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (!short.TryParse(Year.Trim(), out var year))
        {
            ShowErrors(["Year: enter a number, e.g. 2021."]);
            return;
        }

        var request = new NewBookRequest(
            Title,
            SplitNames(Authors),
            SplitNames(Genres),
            year,
            Isbn,
            Publisher,
            InventoryNumber);

        // Перевіряємо до запиту в базу; сервіс однаково перевірить ще раз (межа довіри)
        var errors = BookValidator.Validate(request);
        if (errors.Count > 0)
        {
            ShowErrors(errors);
            return;
        }

        IsBusy = true;
        try
        {
            await _bookService.AddBookAsync(request, _userId);
        }
        catch (BookValidationException ex)
        {
            ShowErrors(ex.Errors);
            return;
        }
        catch (BookManagementException ex)
        {
            ShowErrors([ex.Message]);
            return;
        }
        catch (UnauthorizedAccessException)
        {
            ShowErrors(["You do not have permission to add books."]);
            return;
        }
        catch (Exception)
        {
            ShowErrors(["Could not save the book to the database. Try again later."]);
            return;
        }
        finally
        {
            IsBusy = false;
        }

        ErrorText = string.Empty;
        IsSaved = true;
        Saved?.Invoke();
    }

    private static IReadOnlyList<string> SplitNames(string value) =>
        value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private void ShowErrors(IEnumerable<string> errors) => ErrorText = string.Join(Environment.NewLine, errors);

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
