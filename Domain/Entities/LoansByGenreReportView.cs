namespace Domain.Entities
{
    public class LoansByGenreReportView
    {
        public string Genre { get; set; } = string.Empty;
        public long LoansCount { get; set; }
    }
}