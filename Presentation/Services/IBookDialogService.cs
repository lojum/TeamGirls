namespace Presentation.Services;

// Відкриває модальне вікно «New Book»; повертає true, якщо книгу збережено
public interface IBookDialogService
{
    bool ShowNewBookDialog(long userId);
}
