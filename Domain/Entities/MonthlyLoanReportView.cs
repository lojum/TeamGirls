namespace Domain.Entities
{
    public class MonthlyLoanReportView
    {
        public DateTime Month { get; set; }
        public long LoansCount { get; set; }
        public long ReturnedCount { get; set; }
    }
}