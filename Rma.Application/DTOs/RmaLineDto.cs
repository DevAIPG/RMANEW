using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rma.Application.DTOs
{
    public class RmaLineDto
    {
        public int Id { get; set; }
        public string? Invoice { get; set; }
        public int InvoiceLineSequence { get; set; }
        public string? PartNumber { get; set; }
        public string? Action { get; set; }
        public string? BuiltLocation { get; set; }
        public decimal AuthorizedReturnQuantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal UnitCost { get; set; }
        public string? ReturnCode { get; set; }
        public bool WasCarGenerated { get; set; }
    }
}
