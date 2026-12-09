using System.Collections.Generic;

namespace Domain.Entities
{
    public class Location
    {
        public int LocationId { get; set; }
        public string Room { get; set; } = string.Empty;
        public string Shelf { get; set; } = string.Empty;

        public virtual ICollection<BookCopy> Copies { get; set; } = new List<BookCopy>();
    }
}
