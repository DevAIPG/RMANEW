using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RMA.Domain.Entities.Macola;

namespace RMA.Infrastructure.Persistence.Macola.Configurations
{
    internal sealed class InvoiceHistoryLineConfiguration : IEntityTypeConfiguration<InvoiceHistoryLine>
    {
        public void Configure(EntityTypeBuilder<InvoiceHistoryLine> builder)
        {
            builder.ToTable("OELINHST_SQL");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("ID").HasColumnType("numeric(9, 0)");
            builder.Property(x => x.InvoiceNumber).HasColumnName("inv_no").HasMaxLength(8);
            builder.Property(x => x.InvoiceLineSequence).HasColumnName("line_seq_no");
            builder.Property(x => x.ItemNumber).HasColumnName("item_no").HasMaxLength(30);
            builder.Property(x => x.Description).HasColumnName("item_desc_1").HasMaxLength(30);
            builder.Property(x => x.Location).HasColumnName("loc").HasMaxLength(3);
            builder.Property(x => x.QuantityShipped).HasColumnName("qty_to_ship").HasPrecision(13, 4);
            builder.Property(x => x.UnitPrice).HasColumnName("unit_price").HasPrecision(16, 6);
            builder.Property(x => x.UnitCost).HasColumnName("unit_cost").HasPrecision(16, 6);
            builder.Property(x => x.CustomerNumber).HasColumnName("cus_no").HasMaxLength(20);
        }
    }
}
