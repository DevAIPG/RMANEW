using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RMA.Domain.Entities.M10;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Infrastructure.Persistence.Macola10.Configurations
{
    internal sealed class RmaRequestConfiguration : IEntityTypeConfiguration<RmaRequest>
    {
        public void Configure(EntityTypeBuilder<RmaRequest> builder)
        {
            builder.ToTable("CSEXSW_Rma", "dbo");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("Id");
            builder.Property(x => x.RequestNumber).HasColumnName("Rmarequest").HasMaxLength(8);
            builder.Property(x => x.RmaId).HasColumnName("turno").HasMaxLength(8);
            builder.Property(x => x.Comment).HasColumnName("Comment");
            builder.Property(x => x.RequestDate).HasColumnName("Date").HasMaxLength(25);
            builder.Property(x => x.PartNumber).HasColumnName("Customerpartno").HasMaxLength(25);
            builder.Property(x => x.GenerateCorrectiveActionRequest).HasColumnName("Crearcar");
            builder.Property(x => x.PurchaseOrder).HasColumnName("Customerpo").HasMaxLength(25);
            builder.Property(x => x.Complaint).HasColumnName("Customercomplait");
            builder.Property(x => x.Description).HasColumnName("Description").HasMaxLength(29);
            builder.Property(x => x.RequestType).HasColumnName("Rmatypeofrequest").HasMaxLength(64);
            builder.Property(x => x.TotalValue).HasColumnName("Totalrmavalues");
            builder.Property(x => x.BuiltLocation).HasColumnName("Wherebuilt").HasMaxLength(8);
            builder.Property(x => x.RMA500).HasColumnName("RMA500").HasMaxLength(64);
            builder.Property(x => x.ShipTo).HasColumnName("Ship_To").HasMaxLength(64);
            builder.Property(x => x.CustomerServiceRepName).HasColumnName("Preparado").HasMaxLength(64);
            builder.Property(x => x.SubmitStatus).HasColumnName("Sumbit").HasMaxLength(20);
            builder.Property(x => x.CorrectiveActionRequestId).HasColumnName("Car").HasMaxLength(2000);
            builder.Property(x => x.RequestStatus).HasColumnName("Status").HasMaxLength(20);
            builder.Property(x => x.ApproverName).HasColumnName("Approver").HasMaxLength(64);
            builder.Property(x => x.CustomerId).HasColumnName("Customer").HasMaxLength(8);
            builder.Property(x => x.ContactName).HasColumnName("Contact").HasMaxLength(40);
            builder.Property(x => x.PhoneNumber).HasColumnName("Phone").HasMaxLength(20);
            builder.Property(x => x.ExtensionNumber).HasColumnName("Ext").HasMaxLength(4);
            builder.Property(x => x.ContactEmail).HasColumnName("Email").HasMaxLength(128);
            builder.Property(x => x.FaxNumber).HasColumnName("Fax").HasMaxLength(20);
            builder.Property(x => x.CompanyEmail).HasColumnName("Company").HasMaxLength(128);
            builder.Property(x => x.CustomerServiceRepId).HasColumnName("res_id");
            builder.Property(x => x.ApproverId).HasColumnName("res_id_approver");
            builder.Property(x => x.RequestReason).HasColumnName("reason").HasMaxLength(100);
            builder.Property(x => x.ApprovedDate).HasColumnName("date_approved");
            builder.HasMany(x => x.RequestLines).WithOne(x => x.RmaRequest).HasForeignKey(x => x.RmaRequestId);
            builder.HasMany(x => x.Attachments).WithOne(x => x.RmaRequest).HasForeignKey(x => x.RequestId);
        }
    }

}
