using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RMA.Domain.Entities.Macola;

namespace RMA.Infrastructure.Persistence.Macola.Configurations
{
    internal sealed class InventoryItemConfiguration : IEntityTypeConfiguration<InventoryItem>
    {
        public void Configure(EntityTypeBuilder<InventoryItem> builder)
        {
            builder.ToTable("imitmidx_sql");
            builder.HasKey(x => x.ItemNumber);
            builder.Property(x => x.ItemNumber).HasColumnName("item_no").HasMaxLength(30);
            builder.Property(x => x.Description).HasColumnName("item_desc_1").HasMaxLength(30);
        }
    }
}
