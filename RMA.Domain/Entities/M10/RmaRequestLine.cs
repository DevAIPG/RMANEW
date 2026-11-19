using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Domain.Entities.M10
{
    public class RmaRequestLine
    {
        public int Id { get; set; }
        public int RmaRequestId { get; set; }
        public string? InvoiceNumber { get; set; }
        public short InvoiceLineSequence { get; set; }
        public int RequestLineSequence { get; set; }
        public string? PartNumber { get; set; }
        public string? Location { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitCost { get; set; }
        public decimal UnitPrice { get; set; }
        public string? Action { get; set; }
        public string? ReturnCode { get; set; }
        public bool GenerateCar { get; set; }
        public RmaRequest? RmaRequest { get; set; }
    }
}
