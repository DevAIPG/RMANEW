using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Domain.Entities.Macola
{
    public class Customer
    {
        public int Id { get; set; }
        public string? CustomerNumber { get; set; }       // cus_no
        public string? DebtorNumber { get; set; }         // debnr
        public string? Name { get; set; }                 // cus_name
        public string? AddressLine1 { get; set; }         // addr_1
        public string? AddressLine2 { get; set; }         // addr_2
        public string? AddressLine3 { get; set; }         // addr_3
        public string? City { get; set; }
        public string? State { get; set; }
        public string? ZipCode { get; set; }
        public string? Country { get; set; }
        public string? PhoneNumber { get; set; }          // phone_no
        public string? FaxNumber { get; set; }            // fax_no
        public DateTime RegistryDate { get; set; }        // start_dt
        public int? SalesPersonId { get; set; }           // slspsn_no
        public string? Type { get; set; }                 // cus_type_cd
        public string? StatementFrequency { get; set; }   // stm_freq
        public double CreditLimit { get; set; }           // cr_lmt
        public string? CreditRating { get; set; }         // cr_rating
        public string? HoldFlag { get; set; }             // hold_fg
        public string? FinanceChargeFlag { get; set; }    // fin_chg_fg
        public string? Origin { get; set; }
        public string? Currency { get; set; }
        public string? ParentCustomerNumber { get; set; } // par_cus_no
        public int? ParentCustomerFlag { get; set; }      // par_cus_fg
        public string? ShipmentMethod { get; set; }       // ship_via_cd
        public string? UpsZone { get; set; }              // ups_zone
        public string? PaymentTerms { get; set; }         // ar_terms_cd
        public double DiscountPercentage { get; set; }    // dsc_pct
        public string? IsTaxable { get; set; }            // txbl_fg
        public string? TaxCode1 { get; set; }             // tax_cd
        public string? TaxCode2 { get; set; }             // tax_cd_2
        public string? TaxCode3 { get; set; }             // tax_cd_3
        public string? ExemptionNumber { get; set; }      // exempt_no
        public decimal? Balance { get; set; }
        public string? AllowSubstituteItem { get; set; }  // allow_sb_item
        public string? AllowBackOrders { get; set; }      // allow_bo
        public string? AllowPartialShipments { get; set; }// allow_part_ship
        public string? PrintDunningLetters { get; set; }  // print_dunn_fg
        public string? Comment1 { get; set; }             // cmt_1
        public string? Comment2 { get; set; }             // cmt_2
        public string? TaxSchedule { get; set; }          // tax_sched
        public string? CreditCardDescription { get; set; }// cr_card_1_desc
        public byte[]? EncryptedCreditCard { get; set; }  // cr_card_1_acct
        public DateTime? CreditCardExpirationDate { get; set; } // cr_card_1_exp_dt
        public string? CreditCardHolder { get; set; }     // cr_card_1_hldr
        public string? UserDefinedField1 { get; set; }    // user_def_fld_1
        public string? UserDefinedField2 { get; set; }    // user_def_fld_2
        public string? UserDefinedField3 { get; set; }    // user_def_fld_3
        public string? UserDefinedField4 { get; set; }    // user_def_fld_4
        public string? UserDefinedField5 { get; set; }    // user_def_fld_5
        public byte? DefaultInvoiceForm { get; set; }     // dflt_inv_form
        public string? Location { get; set; }             // loc
        public string? Note1 { get; set; }                // cus_note_1
        public string? Note2 { get; set; }                // cus_note_2
        public string? Note3 { get; set; }                // cus_note_3
        public string? Note4 { get; set; }                // cus_note_4
        public string? Note5 { get; set; }                // cus_note_5
        public string? TerritoryCode { get; set; }        // terr
        public DateTime? UserDefinedDate { get; set; }    // user_dt
        public double UserAmount { get; set; }            // user_amount
        public string? Email { get; set; }                // email_address
        public string? TaxId { get; set; }                // tax_id
        public string? BillParent { get; set; }           // bill_parent_fg
        public string? Url { get; set; }
        public string? AlternateAddressCode { get; set; } // cus_alt_adr_cd
        public string? PaymentMethod { get; set; }        // payment_method

        public List<CustomerShippingAddress> ShippingAddresses { get; set; } = [];
    }
}
