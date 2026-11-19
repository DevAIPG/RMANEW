using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Domain.Entities.Macola
{
    public class RmaLine
    {
        public decimal Id { get; set; }
        public string RmaNumber { get; set; } = string.Empty;
        public short RmaLineNumber { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public short InvoiceLineNumber { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public short OrderLineNumber { get; set; }
        public string ItemNumber { get; set; } = string.Empty;
        public string? CustomerItemNumber { get; set; }
        public string? Description1 { get; set; }
        public string? Description2 { get; set; }
        public string? Location { get; set; }
        public string? ReasonCode { get; set; }
        public string? Status { get; set; }
        public decimal? AuthorizedQuantity { get; set; }
        public decimal? ReturnedQuantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal? UnitCost { get; set; }
        public decimal? UnitWeight { get; set; }
        public decimal? DiscountPercent { get; set; }
        public string? UnitOfMeasure { get; set; }
        public decimal? UnitOfMeasureRatio { get; set; }
        public string? CustomerNumber { get; set; }
        public string? UserName { get; set; }
    }
}
