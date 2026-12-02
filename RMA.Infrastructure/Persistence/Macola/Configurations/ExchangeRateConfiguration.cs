using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RMA.Domain.Entities.Macola;

namespace RMA.Infrastructure.Persistence.Macola.Configurations
{
    internal sealed class ExchangeRateConfiguration : IEntityTypeConfiguration<ExchangeRate>
    {
        public void Configure(EntityTypeBuilder<ExchangeRate> builder)
        {
            builder.ToTable("rates");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("ID");
            builder.Property(x => x.SourceCurrency).HasColumnName("source_currency").HasMaxLength(3);
            builder.Property(x => x.TargetCurrency).HasColumnName("target_currency").HasMaxLength(3);
            builder.Property(x => x.Date).HasColumnName("date_l");
            builder.Property(x => x.ExchangeRate).HasColumnName("rate_exchange");
        }
    }
}
