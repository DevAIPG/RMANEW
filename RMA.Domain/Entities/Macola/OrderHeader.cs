using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Domain.Entities.Macola
{
    public class OrderHeader
    {
        public int Id { get; set; }
        public string OrderType { get; set; } = string.Empty;
        public string OrderNumber { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;

        public DateTime? EnteredDate { get; set; }
        public DateTime? OrderDate { get; set; }
        public DateTime? ShippingDate { get; set; }
        public DateTime? InvoiceDate { get; set; }

        public string CustomerNumber { get; set; } = string.Empty;
        public string CustomerPurchaseOrder { get; set; } = string.Empty;

        public string? BillToName { get; set; }
        public string? ShipToName { get; set; }

        public decimal? TotalSalesAmount { get; set; }
        public decimal? TotalOrderValue { get; set; }

        public string InvoiceNumber { get; set; } = string.Empty;
        public string RmaNumber { get; set; } = string.Empty;

        public string? ContactName { get; set; }
        public string? PhoneNumber { get; set; }
        public string? EmailAddress { get; set; }

        public Guid Uid { get; set; }
        public byte[] RowVersion { get; set; } = null!;
    }
}
