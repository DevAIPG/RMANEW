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
    internal sealed class RmaRequestAttachmentConfiguration : IEntityTypeConfiguration<RmaRequestAttachment>
    {
        public void Configure(EntityTypeBuilder<RmaRequestAttachment> builder)
        {
            builder.ToTable("CSEXSW_Attachmentrma", "dbo");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("Id");
            builder.Property(x => x.FileName).HasColumnName("Documento").HasMaxLength(128);
            builder.Property(x => x.RequestId).HasColumnName("RmaId");
            builder.HasOne(x => x.RmaRequest).WithMany(x => x.Attachments).HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
