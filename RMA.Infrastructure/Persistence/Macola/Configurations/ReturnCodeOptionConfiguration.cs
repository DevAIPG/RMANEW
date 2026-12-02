using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RMA.Domain.Entities.Macola;

namespace RMA.Infrastructure.Persistence.Macola.Configurations
{
    internal sealed class ReturnCodeOptionConfiguration : IEntityTypeConfiguration<ReturnCodeOption>
    {
        public void Configure(EntityTypeBuilder<ReturnCodeOption> builder)
        {
            builder.ToTable("SYCDEFIL_SQL");
            builder.HasKey(x => x.Code);
            builder.Property(x => x.Code).HasColumnName("sy_code");
            builder.Property(x => x.Type).HasColumnName("cd_type");
            builder.Property(x => x.Description).HasColumnName("code_desc");
        }
    }
}
