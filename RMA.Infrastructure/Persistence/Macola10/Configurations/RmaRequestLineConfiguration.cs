using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RMA.Domain.Entities.M10;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Infrastructure.Persistence.Macola10.Configurations
{
    internal sealed class RmaRequestLineConfiguration : IEntityTypeConfiguration<RmaRequestLine>
    {
        public void Configure(EntityTypeBuilder<RmaRequestLine> builder)
        {
            builder.ToTable("csexsw_coustumer");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("Id");
            builder.Property(x => x.RmaRequestId).HasColumnName("RmaId");
            builder.Property(x => x.InvoiceNumber).HasColumnName("Invoice").HasMaxLength(8);
            builder.Property(x => x.InvoiceLineSequence).HasColumnName("Seq");
            builder.Property(x => x.RequestLineSequence).HasColumnName("rma_seq_no");
            builder.Property(x => x.PartNumber).HasColumnName("Coustumer").HasMaxLength(20);
            builder.Property(x => x.Location).HasColumnName("Loc").HasMaxLength(3);
            builder.Property(x => x.Quantity).HasColumnName("Qty").HasPrecision(13, 4);
            builder.Property(x => x.UnitCost).HasColumnName("Cost").HasPrecision(16, 6);
            builder.Property(x => x.UnitPrice).HasColumnName("Unit").HasPrecision(16, 6);
            builder.Property(x => x.Action).HasColumnName("Action").HasMaxLength(1);
            builder.Property(x => x.ReturnCode).HasColumnName("Retur").HasMaxLength(3);
            builder.Property(x => x.GenerateCar).HasColumnName("Car");
            builder.HasOne(x => x.RmaRequest).WithMany(x => x.RequestLines).HasForeignKey(x => x.RmaRequestId).OnDelete(DeleteBehavior.Cascade);

        }
    }
}
