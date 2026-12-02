namespace RMA.Domain.Entities.Macola
{
    public class InvoiceHistoryLine
    {
        public decimal Id { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public short InvoiceLineSequence { get; set; }
        public string ItemNumber { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? Location { get; set; }
        public decimal? QuantityShipped { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal? UnitCost { get; set; }
        public string CustomerNumber { get; set; } = string.Empty;
    }
}
