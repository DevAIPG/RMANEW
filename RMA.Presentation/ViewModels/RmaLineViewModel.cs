namespace RMA.Presentation.ViewModels
{
    public class RmaLineViewModel
    {
        public int Id { get; set; }
        public string? SelectedInvoice { get; set; }
        public int SelectedInvoiceLineSequence { get; set; }
        public string? SelectedPartNumber { get; set; }
        public string? SelectedAction { get; set; }
        public string? SelectedBuiltLocation { get; set; }
        public decimal AuthorizedReturnQuantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal UnitCost { get; set; }
        public string? SelectedReturnCode { get; set; }
        public bool GenerateCar { get; set; }
    }
}
