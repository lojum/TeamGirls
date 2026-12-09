using System.Text.RegularExpressions;
using DataAccess;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace BusinessLogic.Services;

// Дані нової книги з форми: автори й жанри — списки імен, ISBN і видавець необов'язкові
public sealed record NewBookRequest(
    string Title,
    IReadOnlyList<string> Authors,
    IReadOnlyList<string> Genres,
    short PublicationYear,
    string? Isbn,
    string? Publisher,
    string InventoryNumber);

// Порушення бізнес-правил фонду: такий інвентарний номер уже є, примірник виданий тощо
public sealed class BookManagementException : Exception
{
    public BookManagementException(string message) : base(message)
    {
    }

    public BookManagementException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

// Некоректні дані нової книги: усі знайдені помилки, щоб показати їх разом
public sealed class BookValidationException : Exception
{
    public BookValidationException(IReadOnlyList<string> errors)
        : base("The book data is invalid: " + string.Join(" ", errors))
    {
        Errors = errors;
    }

    public IReadOnlyList<string> Errors { get; }
}

// Перевірка за принципом allow-list: описуємо, що дозволено. Правила збігаються з DOMAIN і CHECK у schema.sql,
// тож сервіс не пропустить того, що відхилить база. Форма може викликати ті самі правила для підказок
public static class BookValidator
{
    public const int MaxTitleLength = 300;
    public const int MaxPersonNameLength = 150;
    public const int MaxGenreLength = 100;
    public const int MaxPublisherLength = 200;
    public const int MaxInventoryNumberLength = 30;
    public const int MaxWriteOffReasonLength = 500;
    public const short MinYear = 1000;
    public const short MaxYear = 2100;

    // DOMAIN isbn_code: ISBN-10 або ISBN-13, дефіси й пробіли ігноруються
    private static readonly Regex IsbnPattern = new(@"^(\d{9}[\dXx]|\d{13})$", RegexOptions.CultureInvariant);

    public static bool IsValidIsbn(string isbn) =>
        IsbnPattern.IsMatch(Regex.Replace(isbn, @"[-\s]", string.Empty));

    public static IReadOnlyList<string> Validate(NewBookRequest request)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > MaxTitleLength)
            errors.Add($"Title: 1–{MaxTitleLength} characters.");

        var authors = CleanNames(request.Authors);
        if (authors.Count == 0)
            errors.Add("Authors: enter at least one author.");
        else if (authors.Any(a => a.Length > MaxPersonNameLength))
            errors.Add($"Authors: each name up to {MaxPersonNameLength} characters.");

        if (CleanNames(request.Genres).Any(g => g.Length > MaxGenreLength))
            errors.Add($"Genres: each name up to {MaxGenreLength} characters.");

        if (request.PublicationYear < MinYear || request.PublicationYear > MaxYear)
            errors.Add($"Year: {MinYear}–{MaxYear}.");

        if (!string.IsNullOrWhiteSpace(request.Isbn) && !IsValidIsbn(request.Isbn))
            errors.Add("ISBN: 10 or 13 digits (ISBN-10 may end with X), dashes allowed.");

        if (request.Publisher is not null && request.Publisher.Trim().Length > MaxPublisherLength)
            errors.Add($"Publisher: up to {MaxPublisherLength} characters.");

        if (string.IsNullOrWhiteSpace(request.InventoryNumber)
            || request.InventoryNumber.Trim().Length > MaxInventoryNumberLength)
            errors.Add($"Inventory number: 1–{MaxInventoryNumberLength} characters.");

        return errors;
    }

    // Порожні рядки прибираємо, однакові імена (без урахування регістру) лишаємо один раз
    public static IReadOnlyList<string> CleanNames(IEnumerable<string>? names) =>
        (names ?? [])
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n.Trim())
            .DistinctBy(n => n.ToLowerInvariant())
            .ToList();
}

public interface IBookManagementService
{
    Task<BookCopy> AddBookAsync(NewBookRequest request, long userId);
    Task<BookCopy> WriteOffCopyAsync(string inventoryNumber, string? reason, long userId);
}

public sealed class BookManagementService : IBookManagementService
{
    private readonly SmartLibDbContext _context;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BookManagementService> _logger;

    public BookManagementService(SmartLibDbContext context, TimeProvider timeProvider,
        ILogger<BookManagementService>? logger = null)
    {
        _context = context;
        _timeProvider = timeProvider;
        _logger = logger ?? NullLogger<BookManagementService>.Instance;
    }

    public async Task<BookCopy> AddBookAsync(NewBookRequest request, long userId)
    {
        // Додавати книги можуть бібліотекар і адміністратор — перевірка в сервісі, а не лише в інтерфейсі
        await EnsureRoleAsync(userId, "add books", UserRole.Librarian, UserRole.Admin);

        var errors = BookValidator.Validate(request);
        if (errors.Count > 0)
        {
            _logger.LogWarning("Book rejected: {ErrorCount} validation errors", errors.Count);
            throw new BookValidationException(errors);
        }

        var inventoryNumber = request.InventoryNumber.Trim();
        var isbn = string.IsNullOrWhiteSpace(request.Isbn) ? null : request.Isbn.Trim();

        if (await _context.BookCopies.AnyAsync(c => c.InventoryNumber == inventoryNumber))
            throw Reject("A copy with this inventory number already exists.");

        if (isbn is not null && await _context.Books.AnyAsync(b => b.Isbn == isbn))
            throw Reject("A book with this ISBN already exists.");

        var book = new Book
        {
            Title = request.Title.Trim(),
            Isbn = isbn,
            PublicationYear = request.PublicationYear,
            Publisher = string.IsNullOrWhiteSpace(request.Publisher) ? null : request.Publisher.Trim()
        };

        foreach (var name in BookValidator.CleanNames(request.Authors))
            book.Authors.Add(await FindOrCreateAuthorAsync(name));

        foreach (var name in BookValidator.CleanNames(request.Genres))
            book.Genres.Add(await FindOrCreateGenreAsync(name));

        var copy = new BookCopy
        {
            Book = book,
            InventoryNumber = inventoryNumber,
            Status = CopyStatus.Available,
            AcquiredAt = _timeProvider.GetUtcNow().UtcDateTime.Date
        };
        _context.BookCopies.Add(copy);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        })
        {
            // Інший користувач встиг додати той самий інвентарний номер або ISBN між перевіркою і збереженням
            DetachAddedEntries();
            _logger.LogWarning("Book rejected: inventory number or ISBN was added by another user at the same time");
            throw new BookManagementException("This inventory number or ISBN already exists. Refresh and try again.", exception);
        }
        catch (Exception exception)
        {
            DetachAddedEntries();
            _logger.LogError(exception, "Failed to add a book with copy {InventoryNumber}", inventoryNumber);
            throw;
        }

        _logger.LogInformation("Book {BookId} with copy {InventoryNumber} added by user {UserId}",
            book.BookId, inventoryNumber, userId);
        return copy;
    }

    public async Task<BookCopy> WriteOffCopyAsync(string inventoryNumber, string? reason, long userId)
    {
        // Нефункціональна вимога безпеки: списувати книги може лише адміністратор
        await EnsureRoleAsync(userId, "write off copies", UserRole.Admin);

        if (string.IsNullOrWhiteSpace(inventoryNumber))
            throw Reject("Enter the item's inventory number.");

        var cleanReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (cleanReason?.Length > BookValidator.MaxWriteOffReasonLength)
            throw Reject($"Write-off reason: up to {BookValidator.MaxWriteOffReasonLength} characters.");

        var number = inventoryNumber.Trim();
        var copy = await _context.BookCopies.FirstOrDefaultAsync(c => c.InventoryNumber == number);
        if (copy == null)
            throw Reject("No book copy found with that inventory number.");

        if (copy.Status == CopyStatus.WrittenOff)
            throw Reject("This copy is already written off.");

        var hasActiveLoan = await _context.Loans.AnyAsync(l => l.CopyId == copy.CopyId && l.ReturnedAt == null);
        if (copy.Status != CopyStatus.Available || hasActiveLoan)
            throw Reject("Only an available copy can be written off. Return it or cancel the reservation first.");

        // CHECK ck_writeoff_consistent: у списаного примірника обов'язково є дата списання
        copy.Status = CopyStatus.WrittenOff;
        copy.WrittenOffAt = _timeProvider.GetUtcNow().UtcDateTime.Date;
        copy.WriteOffReason = cleanReason;

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (Exception exception)
        {
            // Відкочуємо зміни в контексті, щоб наступна дія у вікні не зберегла їх випадково
            var entry = _context.Entry(copy);
            entry.CurrentValues.SetValues(entry.OriginalValues);
            entry.State = EntityState.Unchanged;
            _logger.LogError(exception, "Failed to write off copy {InventoryNumber}", number);
            throw;
        }

        // Аудит (Repudiation у STRIDE): хто і що списав
        _logger.LogInformation("Copy {InventoryNumber} written off by admin {UserId}", number, userId);
        return copy;
    }

    private async Task EnsureRoleAsync(long userId, string action, params UserRole[] allowedRoles)
    {
        var allowed = await _context.Users
            .AnyAsync(u => u.UserId == userId && u.IsActive && allowedRoles.Contains(u.Role));

        if (!allowed)
        {
            _logger.LogWarning("Unauthorized attempt to {Action} by user {UserId}", action, userId);
            throw new UnauthorizedAccessException($"You do not have permission to {action}.");
        }
    }

    // Імена порівнюємо без урахування регістру, щоб не створювати дублікати авторів і жанрів
    private async Task<Author> FindOrCreateAuthorAsync(string fullName)
    {
        var lower = fullName.ToLower();
        return await _context.Authors.FirstOrDefaultAsync(a => a.FullName.ToLower() == lower)
            ?? new Author { FullName = fullName };
    }

    private async Task<Genre> FindOrCreateGenreAsync(string name)
    {
        var lower = name.ToLower();
        return await _context.Genres.FirstOrDefaultAsync(g => g.Name.ToLower() == lower)
            ?? new Genre { Name = name };
    }

    private BookManagementException Reject(string message)
    {
        _logger.LogWarning("Book operation rejected: {Reason}", message);
        return new BookManagementException(message);
    }

    private void DetachAddedEntries()
    {
        foreach (var entry in _context.ChangeTracker.Entries().Where(e => e.State == EntityState.Added).ToList())
        {
            entry.State = EntityState.Detached;
        }
    }
}
