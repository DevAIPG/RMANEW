using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RMA.Domain.Entities.Macola;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Infrastructure.Persistence.Macola.Configurations
{
    internal sealed class OrderHeaderConfiguration : IEntityTypeConfiguration<OrderHeader>
    {
        public void Configure(EntityTypeBuilder<OrderHeader> builder)
        {
            builder.ToTable("oeordhdr_sql");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("ID");
            builder.Property(x => x.OrderType).HasColumnName("ord_type");
            builder.Property(x => x.OrderNumber).HasColumnName("ord_no");
            builder.Property(x => x.Status).HasColumnName("status");
            builder.Property(x => x.EnteredDate).HasColumnName("entered_dt");
            builder.Property(x => x.OrderDate).HasColumnName("ord_dt");
            builder.Property(x => x.ShippingDate).HasColumnName("shipping_dt");
            builder.Property(x => x.InvoiceDate).HasColumnName("inv_dt");
            builder.Property(x => x.CustomerNumber).HasColumnName("cus_no");
            builder.Property(x => x.CustomerPurchaseOrder).HasColumnName("oe_po_no");
            builder.Property(x => x.BillToName).HasColumnName("bill_to_name");
            builder.Property(x => x.ShipToName).HasColumnName("ship_to_name");
            builder.Property(x => x.TotalSalesAmount).HasColumnName("tot_sls_amt");
            builder.Property(x => x.TotalOrderValue).HasColumnName("tot_dollars");
            builder.Property(x => x.InvoiceNumber).HasColumnName("inv_no");
            builder.Property(x => x.RmaNumber).HasColumnName("rma_no");
            builder.Property(x => x.ContactName).HasColumnName("contact_1");
            builder.Property(x => x.PhoneNumber).HasColumnName("phone_number");
            builder.Property(x => x.EmailAddress).HasColumnName("email_address");
            builder.Property(x => x.Uid).HasColumnName("Uid");
            builder.Property(x => x.RowVersion).HasColumnName("RowVersion").IsRowVersion();
        }
    }
}
