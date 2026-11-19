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
    internal class RmaLineConfiguration : IEntityTypeConfiguration<RmaLine>
    {
        public void Configure(EntityTypeBuilder<RmaLine> builder)
        {
            builder.ToTable("oerdtfil_sql");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("ID");
            builder.Property(x => x.RmaNumber).HasColumnName("rma_no");
            builder.Property(x => x.RmaLineNumber).HasColumnName("rma_seq_no");
            builder.Property(x => x.InvoiceNumber).HasColumnName("apply_to_invc_no");
            builder.Property(x => x.InvoiceLineNumber).HasColumnName("apply_to_seq_no");
            builder.Property(x => x.OrderNumber).HasColumnName("oe_ord_no");
            builder.Property(x => x.OrderLineNumber).HasColumnName("oe_unique_seq_no");
            builder.Property(x => x.ItemNumber).HasColumnName("item_no");
            builder.Property(x => x.CustomerItemNumber).HasColumnName("cus_item_no");
            builder.Property(x => x.Description1).HasColumnName("item_desc_1");
            builder.Property(x => x.Description2).HasColumnName("item_desc_2");
            builder.Property(x => x.Location).HasColumnName("loc");
            builder.Property(x => x.ReasonCode).HasColumnName("reason_cd");
            builder.Property(x => x.Status).HasColumnName("status");
            builder.Property(x => x.AuthorizedQuantity).HasColumnName("rma_qty_rtn_auth");
            builder.Property(x => x.ReturnedQuantity).HasColumnName("rma_qty_rtn_actual");
            builder.Property(x => x.UnitPrice).HasColumnName("oe_unit_price");
            builder.Property(x => x.UnitCost).HasColumnName("oe_unit_cost");
            builder.Property(x => x.UnitWeight).HasColumnName("oe_unit_weight");
            builder.Property(x => x.DiscountPercent).HasColumnName("discount_pct");
            builder.Property(x => x.UnitOfMeasure).HasColumnName("uom");
            builder.Property(x => x.UnitOfMeasureRatio).HasColumnName("uom_ratio");
            builder.Property(x => x.CustomerNumber).HasColumnName("oe_cus_no");
            builder.Property(x => x.UserName).HasColumnName("line_user_name");
        }
    }
}
