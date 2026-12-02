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
    internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
    {
        public void Configure(EntityTypeBuilder<Customer> builder)
        {
            builder.ToView("arcusfil_sql");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("ID");
            builder.Property(x => x.CustomerNumber).HasColumnName("cus_no");
            builder.Property(x => x.DebtorNumber).HasColumnName("debnr");
            builder.Property(x => x.Name).HasColumnName("cus_name");
            builder.Property(x => x.AddressLine1).HasColumnName("addr_1");
            builder.Property(x => x.AddressLine2).HasColumnName("addr_2");
            builder.Property(x => x.AddressLine3).HasColumnName("addr_3");
            builder.Property(x => x.City).HasColumnName("city");
            builder.Property(x => x.State).HasColumnName("state");
            builder.Property(x => x.ZipCode).HasColumnName("zip");
            builder.Property(x => x.Country).HasColumnName("country");
            builder.Property(x => x.PhoneNumber).HasColumnName("phone_no");
            builder.Property(x => x.FaxNumber).HasColumnName("fax_no");
            builder.Property(x => x.RegistryDate).HasColumnName("start_dt");
            builder.Property(x => x.SalesPersonId).HasColumnName("slspsn_no");
            builder.Property(x => x.Type).HasColumnName("cus_type_cd");
            builder.Property(x => x.StatementFrequency).HasColumnName("stm_freq");
            builder.Property(x => x.CreditLimit).HasColumnName("cr_lmt");
            builder.Property(x => x.CreditRating).HasColumnName("cr_rating");
            builder.Property(x => x.HoldFlag).HasColumnName("hold_fg");
            builder.Property(x => x.FinanceChargeFlag).HasColumnName("fin_chg_fg");
            builder.Property(x => x.Origin).HasColumnName("origin");
            builder.Property(x => x.Currency).HasColumnName("curr_cd");
            builder.Property(x => x.ParentCustomerNumber).HasColumnName("par_cus_no");
            builder.Property(x => x.ParentCustomerFlag).HasColumnName("par_cus_fg");
            builder.Property(x => x.ShipmentMethod).HasColumnName("ship_via_cd");
            builder.Property(x => x.UpsZone).HasColumnName("ups_zone");
            builder.Property(x => x.PaymentTerms).HasColumnName("ar_terms_cd");
            builder.Property(x => x.DiscountPercentage).HasColumnName("dsc_pct");
            builder.Property(x => x.IsTaxable).HasColumnName("txbl_fg");
            builder.Property(x => x.TaxCode1).HasColumnName("tax_cd");
            builder.Property(x => x.TaxCode2).HasColumnName("tax_cd_2");
            builder.Property(x => x.TaxCode3).HasColumnName("tax_cd_3");
            builder.Property(x => x.ExemptionNumber).HasColumnName("exempt_no");
            builder.Property(x => x.Balance).HasColumnName("balance");
            builder.Property(x => x.AllowSubstituteItem).HasColumnName("allow_sb_item");
            builder.Property(x => x.AllowBackOrders).HasColumnName("allow_bo");
            builder.Property(x => x.AllowPartialShipments).HasColumnName("allow_part_ship");
            builder.Property(x => x.PrintDunningLetters).HasColumnName("print_dunn_fg");
            builder.Property(x => x.Comment1).HasColumnName("cmt_1");
            builder.Property(x => x.Comment2).HasColumnName("cmt_2");
            builder.Property(x => x.TaxSchedule).HasColumnName("tax_sched");
            builder.Property(x => x.CreditCardDescription).HasColumnName("cr_card_1_desc");
            builder.Property(x => x.EncryptedCreditCard).HasColumnName("cr_card_1_acct");
            builder.Property(x => x.CreditCardExpirationDate).HasColumnName("cr_card_1_exp_dt");
            builder.Property(x => x.CreditCardHolder).HasColumnName("cr_card_1_hldr");
            builder.Property(x => x.UserDefinedField1).HasColumnName("user_def_fld_1");
            builder.Property(x => x.UserDefinedField2).HasColumnName("user_def_fld_2");
            builder.Property(x => x.UserDefinedField3).HasColumnName("user_def_fld_3");
            builder.Property(x => x.UserDefinedField4).HasColumnName("user_def_fld_4");
            builder.Property(x => x.UserDefinedField5).HasColumnName("user_def_fld_5");
            builder.Property(x => x.DefaultInvoiceForm).HasColumnName("dflt_inv_form");
            builder.Property(x => x.Location).HasColumnName("loc");
            builder.Property(x => x.Note1).HasColumnName("cus_note_1");
            builder.Property(x => x.Note2).HasColumnName("cus_note_2");
            builder.Property(x => x.Note3).HasColumnName("cus_note_3");
            builder.Property(x => x.Note4).HasColumnName("cus_note_4");
            builder.Property(x => x.Note5).HasColumnName("cus_note_5");
            builder.Property(x => x.TerritoryCode).HasColumnName("terr");
            builder.Property(x => x.UserDefinedDate).HasColumnName("user_dt");
            builder.Property(x => x.UserAmount).HasColumnName("user_amount");
            builder.Property(x => x.Email).HasColumnName("email_address");
            builder.Property(x => x.TaxId).HasColumnName("tax_id");
            builder.Property(x => x.BillParent).HasColumnName("bill_parent_fg");
            builder.Property(x => x.Url).HasColumnName("url");
            builder.Property(x => x.AlternateAddressCode).HasColumnName("cus_alt_adr_cd");
            builder.Property(x => x.PaymentMethod).HasColumnName("payment_method");

            builder.HasIndex(x => x.CustomerNumber)
                .IsUnique();

            builder.HasMany(x => x.ShippingAddresses)
                .WithOne(x => x.Customer)
                .HasForeignKey(x => x.CustomerNumber)
                .HasPrincipalKey(x => x.CustomerNumber);
        }
    }
}
