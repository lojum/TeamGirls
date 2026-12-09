namespace Domain.Entities
{
    public class BookCatalogView
    {
        public long BookId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? ISBN { get; set; } 
        public short PublicationYear { get; set; }
        public string? Publisher { get; set; } 
        public string Authors { get; set; } = string.Empty; 
        public string Genres { get; set; } = string.Empty;  
        public long TotalCopies { get; set; }
        public long AvailableCopies { get; set; }
    }
}