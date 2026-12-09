using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Input;
using BusinessLogic.Services;
using Domain.Entities;
using Presentation.Commands;
using Presentation.Services;

namespace Presentation.ViewModels
{
    public sealed class AdminDashboardViewModel : INotifyPropertyChanged
    {
        private const int PageSize = 10;
        private readonly IAdminDashboardService _dashboardService;
        private readonly IWindowNavigationService _navigationService;
        private readonly IReportService? _reportService;
        private int _currentPage;
        private string _searchText = string.Empty;
        private string _selectedOverdueFilter = "0";
        private string _activeSection = "Dashboard";

        public event PropertyChangedEventHandler? PropertyChanged;

        public ObservableCollection<DebtorRow> Debtors { get; } = new();
        public ObservableCollection<DebtorRow> DebtorsPage { get; } = new();
        public ObservableCollection<CatalogRow> Catalog { get; } = new();
        public ObservableCollection<ReaderRow> Readers { get; } = new();
        public ObservableCollection<PopularBookReportView> PopularBooksReport { get; } = new();
        public ObservableCollection<MonthlyLoanReportView> MonthlyLoansReport { get; } = new();
        public ObservableCollection<LoansByGenreReportView> LoansByGenreReport { get; } = new();
        public ICollectionView CatalogView { get; }
        public ICollectionView ReadersView { get; }

        public ICommand ShowSectionCommand { get; }
        public ICommand PreviousPageCommand { get; }
        public ICommand NextPageCommand { get; }
        public ICommand LogOutCommand { get; }

        public string TotalBooks { get; private set; } = "0";
        public string ActiveReaders { get; private set; } = "0";
        public string OverdueItems { get; private set; } = "0";
        public string CurrentAdminName { get; private set; } = string.Empty;
        public long CurrentUserId { get; private set; }

        // Списання примірника (розділ Catalog); null, якщо сервіс фонду не підключено
        public WriteOffViewModel? WriteOff { get; }
        public string ReportsMessage { get; private set; } = string.Empty;

        public string ActiveSection
        {
            get => _activeSection;
            private set
            {
                if (_activeSection == value)
                {
                    return;
                }

                _activeSection = value;
                OnPropertyChanged(nameof(ActiveSection));
                OnPropertyChanged(nameof(IsDashboard));
                OnPropertyChanged(nameof(IsDebtorsSection));
                OnPropertyChanged(nameof(IsCatalog));
                OnPropertyChanged(nameof(IsReaders));
                OnPropertyChanged(nameof(IsReports));
            }
        }

        public bool IsDashboard => ActiveSection == "Dashboard";
        public bool IsDebtorsSection => ActiveSection is "Dashboard" or "Debtors";
        public bool IsCatalog => ActiveSection == "Catalog";
        public bool IsReaders => ActiveSection == "Readers";
        public bool IsReports => ActiveSection == "Reports";

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (_searchText == value)
                {
                    return;
                }

                _searchText = value;
                _currentPage = 0;
                CatalogView.Refresh();
                ReadersView.Refresh();
                UpdateDebtorPage();
                OnPropertyChanged(nameof(SearchText));
            }
        }

        public string SelectedOverdueFilter
        {
            get => _selectedOverdueFilter;
            set
            {
                if (_selectedOverdueFilter == value)
                {
                    return;
                }

                _selectedOverdueFilter = value;
                _currentPage = 0;
                UpdateDebtorPage();
                OnPropertyChanged(nameof(SelectedOverdueFilter));
            }
        }

        public bool CanGoToPreviousPage => _currentPage > 0;
        public bool CanGoToNextPage => (_currentPage + 1) * PageSize < FilteredDebtors.Count();

        public string DebtorSummary
        {
            get
            {
                var count = FilteredDebtors.Count();
                var first = count == 0 ? 0 : _currentPage * PageSize + 1;
                var last = Math.Min((_currentPage + 1) * PageSize, count);
                return $"Showing {first} to {last} of {count} debtors";
            }
        }

        private IEnumerable<DebtorRow> FilteredDebtors =>
            Debtors.Where(MatchesSearch)
                .Where(d => !int.TryParse(SelectedOverdueFilter, out var threshold)
                    || d.DaysOverdue >= threshold);

        public AdminDashboardViewModel(
            IAdminDashboardService dashboardService,
            IWindowNavigationService navigationService,
            IReportService? reportService = null,
            IBookManagementService? bookService = null)
        {
            if (bookService is not null)
            {
                WriteOff = new WriteOffViewModel(bookService, () => CurrentUserId, LoadAsync);
            }

            _dashboardService = dashboardService;
            _navigationService = navigationService;
            _reportService = reportService;
            CatalogView = CollectionViewSource.GetDefaultView(Catalog);
            ReadersView = CollectionViewSource.GetDefaultView(Readers);
            CatalogView.Filter = FilterCatalog;
            ReadersView.Filter = FilterReader;

            ShowSectionCommand = new RelayCommand(parameter =>
            {
                if (parameter is string section && IsSupportedSection(section))
                {
                    ActiveSection = section;
                    SearchText = string.Empty;
                }
            });
            PreviousPageCommand = new RelayCommand(_ => ChangePage(-1), _ => CanGoToPreviousPage);
            NextPageCommand = new RelayCommand(_ => ChangePage(1), _ => CanGoToNextPage);
            LogOutCommand = new RelayCommand(_ => _navigationService.ShowMain());
        }

        public void SetAdminName(string adminName)
        {
            CurrentAdminName = adminName;
            OnPropertyChanged(nameof(CurrentAdminName));
        }

        public void SetCurrentUser(long userId, string adminName)
        {
            CurrentUserId = userId;
            SetAdminName(adminName);
        }

        public async Task LoadAsync()
        {
            var snapshot = await _dashboardService.GetSnapshotAsync(CurrentUserId);

            TotalBooks = snapshot.TotalBooks.ToString("N0");
            ActiveReaders = snapshot.ActiveReaders.ToString("N0");
            OverdueItems = snapshot.OverdueItems.ToString("N0");
            OnPropertyChanged(nameof(TotalBooks));
            OnPropertyChanged(nameof(ActiveReaders));
            OnPropertyChanged(nameof(OverdueItems));

            Debtors.Clear();
            foreach (var loan in snapshot.OverdueLoans)
            {
                Debtors.Add(new DebtorRow(
                    loan.ReaderName,
                    loan.BookTitle,
                    loan.DaysOverdue));
            }

            Catalog.Clear();
            foreach (var book in snapshot.Catalog)
            {
                Catalog.Add(new CatalogRow(
                    book.Title,
                    book.Authors,
                    book.PublicationYear,
                    book.CopiesCount));
            }

            Readers.Clear();
            foreach (var reader in snapshot.Readers)
            {
                Readers.Add(new ReaderRow(
                    reader.FullName,
                    reader.Email,
                    reader.Status,
                    reader.ActiveLoans));
            }

            CatalogView.Refresh();
            ReadersView.Refresh();
            UpdateDebtorPage();
            await LoadReportsAsync();
        }

        public async Task LoadReportsAsync()
        {
            if (_reportService is null || CurrentUserId <= 0)
            {
                return;
            }

            IReadOnlyList<PopularBookReportView> popular;
            IReadOnlyList<MonthlyLoanReportView> monthly;
            IReadOnlyList<LoansByGenreReportView> byGenre;
            try
            {
                popular = await _reportService.GetPopularBooksAsync(CurrentUserId);
                monthly = await _reportService.GetMonthlyLoansAsync(CurrentUserId);
                byGenre = await _reportService.GetLoansByGenreAsync(CurrentUserId);
            }
            catch (UnauthorizedAccessException)
            {
                // Помилка звітів не повинна ламати решту панелі: показуємо повідомлення в розділі Reports
                ShowReportsMessage("Reports are available to administrators only.");
                return;
            }
            catch (Exception)
            {
                ShowReportsMessage("Could not load reports from the database. Try again later.");
                return;
            }

            ShowReportsMessage(string.Empty);

            PopularBooksReport.Clear();
            foreach (var item in popular)
            {
                PopularBooksReport.Add(item);
            }

            MonthlyLoansReport.Clear();
            foreach (var item in monthly)
            {
                MonthlyLoansReport.Add(item);
            }

            LoansByGenreReport.Clear();
            foreach (var item in byGenre)
            {
                LoansByGenreReport.Add(item);
            }
        }

        private void ShowReportsMessage(string message)
        {
            ReportsMessage = message;
            OnPropertyChanged(nameof(ReportsMessage));
        }

        private bool MatchesSearch(DebtorRow debtor) =>
            string.IsNullOrWhiteSpace(SearchText)
            || debtor.ReaderName.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
            || debtor.BookTitle.Contains(SearchText, StringComparison.OrdinalIgnoreCase);

        private bool FilterCatalog(object item) =>
            item is CatalogRow book
            && (string.IsNullOrWhiteSpace(SearchText)
                || book.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
                || book.Authors.Contains(SearchText, StringComparison.OrdinalIgnoreCase));

        private bool FilterReader(object item) =>
            item is ReaderRow reader
            && (string.IsNullOrWhiteSpace(SearchText)
                || reader.FullName.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
                || reader.Email.Contains(SearchText, StringComparison.OrdinalIgnoreCase));

        private void ChangePage(int offset)
        {
            var pageCount = Math.Max(1, (int)Math.Ceiling(FilteredDebtors.Count() / (double)PageSize));
            _currentPage = Math.Clamp(_currentPage + offset, 0, pageCount - 1);
            UpdateDebtorPage();
        }

        private void UpdateDebtorPage()
        {
            var visible = FilteredDebtors
                .Skip(_currentPage * PageSize)
                .Take(PageSize)
                .ToList();

            DebtorsPage.Clear();
            foreach (var debtor in visible)
            {
                DebtorsPage.Add(debtor);
            }

            OnPropertyChanged(nameof(DebtorSummary));
            OnPropertyChanged(nameof(CanGoToPreviousPage));
            OnPropertyChanged(nameof(CanGoToNextPage));
            CommandManager.InvalidateRequerySuggested();
        }

        private static bool IsSupportedSection(string section) =>
            section is "Dashboard" or "Catalog" or "Readers" or "Debtors" or "Reports";

        private void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public sealed record DebtorRow(string ReaderName, string BookTitle, int DaysOverdue);
    public sealed record CatalogRow(string Title, string Authors, short PublicationYear, int CopiesCount);
    public sealed record ReaderRow(string FullName, string Email, string Status, int ActiveLoans);
}