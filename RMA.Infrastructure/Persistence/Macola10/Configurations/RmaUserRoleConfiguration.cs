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
    public class RmaUserRoleConfiguration : IEntityTypeConfiguration<RmaUserRole>
    {
        public void Configure(EntityTypeBuilder<RmaUserRole> builder)
        {
            builder.ToTable("CSEXSW_RmaUserRole");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Location)
                .HasMaxLength(25);

            builder.HasOne(x => x.RmaRole)
                .WithMany(x => x.UserRoles)
                .HasForeignKey(x => x.RmaRoleId);

            builder.HasOne(x => x.Employee)
                .WithOne(x => x.UserRole)
                .HasForeignKey<RmaUserRole>(x => x.EmployeeResId)
                .HasPrincipalKey<Employee>(x => x.EmployeeId);
        }
    }
}
