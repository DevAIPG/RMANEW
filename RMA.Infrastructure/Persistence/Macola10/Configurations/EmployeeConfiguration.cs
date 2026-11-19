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
    internal sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
    {
        public void Configure(EntityTypeBuilder<Employee> builder)
        {
            builder.ToTable("humres");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("ID");
            builder.Property(x => x.EmployeeId).HasColumnName("res_id");
            builder.Property(x => x.FullName).HasColumnName("fullname");
            builder.Property(x => x.LastName).HasColumnName("sur_name");
            builder.Property(x => x.FirstName).HasColumnName("first_name");
            builder.Property(x => x.EmailAddress).HasColumnName("mail");
            builder.Property(x => x.UserName).HasColumnName("usr_id");
        }
    }
}