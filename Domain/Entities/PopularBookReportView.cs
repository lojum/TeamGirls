namespace Domain.Entities
{
    public class PopularBookReportView
    {
        public long BookId { get; set; }
        public string Title { get; set; } = string.Empty;
        public long LoansCount { get; set; }
    }
}