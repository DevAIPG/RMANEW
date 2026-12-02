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
    internal sealed class CustomerShippingAddressConfiguration : IEntityTypeConfiguration<CustomerShippingAddress>
    {
        public void Configure(EntityTypeBuilder<CustomerShippingAddress> builder)
        {
            builder.ToView("araltadr_sql");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("ID");
            builder.Property(x => x.CustomerNumber).HasColumnName("cus_no");
            builder.Property(x => x.Code).HasColumnName("cus_alt_adr_cd");
            builder.Property(x => x.ContactName).HasColumnName("contact_1");
            builder.Property(x => x.PhoneNumber).HasColumnName("phone_no");
            builder.Property(x => x.PhoneExtension).HasColumnName("phone_ext");
            builder.Property(x => x.FaxNumber).HasColumnName("fax_no");
            builder.Property(x => x.Email).HasColumnName("email_address");
        }
    }
}
