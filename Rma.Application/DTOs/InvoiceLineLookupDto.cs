namespace Rma.Application.DTOs
{
    public class InvoiceLineLookupDto
    {
        public int Sequence { get; set; }
        public string? PartNumber { get; set; }
        public string? Description { get; set; }
        public string? Location { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal UnitCost { get; set; }
    }
}
